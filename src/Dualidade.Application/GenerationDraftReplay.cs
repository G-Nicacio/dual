using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationReplaySeed(ulong BatchSeed, int AlgorithmVersion, string RulesVersion,
    string CatalogVersion, string TemplateVersion)
{
    public GenerationSeed Build() => new(BatchSeed, AlgorithmVersion, RulesVersion, CatalogVersion, TemplateVersion);
}

// Recipe is a versioned private adapter payload, not evidence or a serialized trusted preview.
public sealed record GenerationReplayEntry(string EntryId, string CandidateId, string RecipeId, ulong Slot,
    ulong RerollRevision, string RecipeVersion, JsonElement Recipe, string PreviewHash)
{
    public override string ToString() => "GenerationReplayEntry (private)";
}

public sealed record GenerationReplaySnapshot(int FormatVersion, Guid CampaignId, long CampaignRevision,
    string BatchId, GenerationReplaySeed Seed, IReadOnlyList<GenerationReplayEntry> Entries,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MasteryBudgetVersion = null)
{
    public override string ToString() => "GenerationReplaySnapshot (private)";
}

public static class GenerationReplayCodec
{
    public const int Version = 1;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    internal static bool Digest(string? text) => text is { Length: 64 }
        && text.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');

    internal static bool Identifier(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 512)
            return false;
        try { StrictUtf8.GetByteCount(text); return true; }
        catch (EncoderFallbackException) { return false; }
    }

    private static bool UniqueProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            return element.EnumerateObject().All(p => names.Add(p.Name) && UniqueProperties(p.Value));
        }
        return element.ValueKind != JsonValueKind.Array || element.EnumerateArray().All(UniqueProperties);
    }

    private static bool Valid(GenerationReplaySnapshot? snapshot)
    {
        if (snapshot is null || snapshot.FormatVersion != Version || snapshot.CampaignId == Guid.Empty
            || snapshot.CampaignRevision < 0 || !Identifier(snapshot.BatchId)
            || snapshot.MasteryBudgetVersion is not null && snapshot.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion
            || snapshot.Seed is not { } seed
            || !Identifier(seed.RulesVersion) || !Identifier(seed.CatalogVersion) || !Identifier(seed.TemplateVersion)
            || snapshot.Entries is null || snapshot.Entries.Count == 0
            || snapshot.Entries.Any(e => e is null || !Identifier(e.EntryId) || !Identifier(e.CandidateId)
                || !Identifier(e.RecipeId) || !Identifier(e.RecipeVersion) || !Digest(e.PreviewHash)
                || e.Recipe.ValueKind != JsonValueKind.Object || !UniqueProperties(e.Recipe))
            || snapshot.Entries.Select(e => e.EntryId).Distinct(StringComparer.Ordinal).Count() != snapshot.Entries.Count)
            return false;
        // Alternatives of the same logical person may have different recipe edits, but not another slot.
        if (snapshot.Entries.GroupBy(e => e.CandidateId, StringComparer.Ordinal)
            .Any(g => g.Select(e => (e.RecipeId, e.Slot)).Distinct().Count() != 1)
            || snapshot.Entries.GroupBy(e => (e.RecipeId, e.Slot))
                .Any(g => g.Select(e => e.CandidateId).Distinct(StringComparer.Ordinal).Count() != 1))
            return false;
        try { _ = seed.Build(); return true; }
        catch (ArgumentException) { return false; }
    }

    public static Result<string> Encode(GenerationReplaySnapshot snapshot)
    {
        try
        {
            if (!Valid(snapshot) || snapshot!.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
                return Result<string>.Fail("invalid_generation_replay_snapshot");
            var json = JsonSerializer.Serialize(snapshot, Options);
            return Decode(json).IsSuccess ? Result<string>.Success(json)
                : Result<string>.Fail("invalid_generation_replay_snapshot");
        }
        catch (JsonException) { return Result<string>.Fail("invalid_generation_replay_snapshot"); }
        catch (InvalidOperationException) { return Result<string>.Fail("invalid_generation_replay_snapshot"); }
    }

    public static Result<GenerationReplaySnapshot> Decode(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > GenerationDraftService.MaximumSnapshotBytes)
            return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot");
        try
        {
            var bytes = StrictUtf8.GetBytes(json);
            if (bytes.Length > GenerationDraftService.MaximumSnapshotBytes)
                return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot");
            using var document = JsonDocument.Parse(bytes);
            if (document.RootElement.ValueKind != JsonValueKind.Object || !UniqueProperties(document.RootElement))
                return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot");
            var value = document.RootElement.Deserialize<GenerationReplaySnapshot>(Options);
            if (!Valid(value))
                return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot");
            var snapshot = value!;
            return Result<GenerationReplaySnapshot>.Success(snapshot with
            {
                Entries = Array.AsReadOnly(snapshot.Entries.Select(e => e with { Recipe = e.Recipe.Clone() }).ToArray())
            });
        }
        catch (JsonException) { return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot"); }
        catch (EncoderFallbackException) { return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot"); }
        catch (InvalidOperationException) { return Result<GenerationReplaySnapshot>.Fail("invalid_generation_replay_snapshot"); }
    }
}

public sealed record GenerationReplaySelection(Guid DraftId, long DraftRevision, long CampaignRevision,
    string SnapshotHash, IReadOnlyList<string> EntryIds,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] GenerationPlacementPlan? Placement = null)
{
    public override string ToString() => "GenerationReplaySelection (private)";
}

public sealed record GenerationPreparedSelection(Guid DraftId, long DraftRevision, long CampaignRevision,
    IReadOnlyList<string> EntryIds)
{
    public override string ToString() => "GenerationPreparedSelection (private, not a commit token)";
}

// The trusted server adapter MUST resolve current recipe pins, evidence, exclusive availability and
// all hard restrictions against the locked state, and rebuild through the generators. It must be bounded
// and pure. A client payload or deserialized preview is never a resolver. No production adapter yet.
public interface IGenerationReplayResolver
{
    Result<CandidateBuildPreview> Rebuild(CampaignState state, GenerationReplaySnapshot snapshot, GenerationReplayEntry entry);
}

public sealed class GenerationDraftReplayService(IGenerationDraftStore store, IGenerationReplayResolver resolver)
{
    public async Task<Result<GenerationPreparedSelection>> Prepare(Guid campaign, UserIdentity actor,
        GenerationReplaySelection selection, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginDraft(campaign, ct);
            var rebuilt = await RebuildLocked(tx, resolver, campaign, actor, selection, ct);
            if (!rebuilt.IsSuccess)
                return Result<GenerationPreparedSelection>.Fail(rebuilt.Error!);
            var value = rebuilt.Value!;
            return Result<GenerationPreparedSelection>.Success(new(value.Document.DraftId, value.Document.Revision,
                tx.State.Revision, Array.AsReadOnly(value.Candidates.Select(c => c.Entry.EntryId).ToArray())));
        }
        catch (KeyNotFoundException) { return Result<GenerationPreparedSelection>.Fail("not_found"); }
    }

    // Caller owns the lock and must not use this result after releasing it.
    internal static async Task<Result<GenerationRebuiltSelection>> RebuildLocked(IGenerationDraftTransaction tx,
        IGenerationReplayResolver resolver, Guid campaign, UserIdentity actor, GenerationReplaySelection selection, CancellationToken ct)
    {
        if (!AccessPolicy.IsGameMaster(tx.State, actor.Id))
            return Result<GenerationRebuiltSelection>.Fail("not_found");
        if (selection.DraftId == Guid.Empty || selection.DraftRevision < 1 || selection.CampaignRevision < 0
            || !GenerationReplayCodec.Digest(selection.SnapshotHash) || selection.EntryIds is null
            || selection.EntryIds.Count == 0 || selection.EntryIds.Any(id => !GenerationReplayCodec.Identifier(id)))
            return Result<GenerationRebuiltSelection>.Fail("invalid_generation_replay_selection");
        var ids = selection.EntryIds.ToArray();
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            return Result<GenerationRebuiltSelection>.Fail("invalid_generation_replay_selection");
        var document = await tx.ReadLatest(selection.DraftId, ct);
        if (document is null)
            return Result<GenerationRebuiltSelection>.Fail("not_found");
        if (!GenerationDraftService.Valid(document, campaign, selection.DraftId))
            return Result<GenerationRebuiltSelection>.Fail("generation_draft_integrity_invalid");
        if (document.Revision != selection.DraftRevision || document.SnapshotHash != selection.SnapshotHash)
            return Result<GenerationRebuiltSelection>.Fail("stale_generation_draft_revision");
        if (document.CampaignRevision != selection.CampaignRevision || tx.State.Revision != selection.CampaignRevision)
            return Result<GenerationRebuiltSelection>.Fail("stale_revision");
        var decoded = GenerationReplayCodec.Decode(document.SnapshotJson);
        if (!decoded.IsSuccess)
            return Result<GenerationRebuiltSelection>.Fail(decoded.Error!);
        var snapshot = decoded.Value!;
        if (snapshot.CampaignId != campaign || snapshot.CampaignRevision != tx.State.Revision)
            return Result<GenerationRebuiltSelection>.Fail("generation_replay_scope_mismatch");
        if (snapshot.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
            return Result<GenerationRebuiltSelection>.Fail("generation_replay_mastery_budget_version_invalid");
        var entries = snapshot.Entries.ToDictionary(e => e.EntryId, StringComparer.Ordinal);
        if (ids.Any(id => !entries.ContainsKey(id)))
            return Result<GenerationRebuiltSelection>.Fail("generation_replay_unknown_entry");
        var chosen = ids.Select(id => entries[id]).ToArray();
        if (chosen.Select(e => e.CandidateId).Distinct(StringComparer.Ordinal).Count() != chosen.Length)
            return Result<GenerationRebuiltSelection>.Fail("generation_replay_duplicate_individual");
        var candidates = new List<GenerationRebuiltCandidate>();
        var exclusive = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in chosen)
        {
            ct.ThrowIfCancellationRequested();
            var rebuilt = resolver.Rebuild(tx.State, snapshot, entry);
            if (!rebuilt.IsSuccess || rebuilt.Value is not { } preview)
                return Result<GenerationRebuiltSelection>.Fail("generation_replay_revalidation_failed");
            var seal = CandidateReplaySeal.Capture(preview, campaign, tx.State.Revision, entry.CandidateId, tx.State);
            if (!seal.IsSuccess || seal.Value != entry.PreviewHash)
                return Result<GenerationRebuiltSelection>.Fail("generation_replay_preview_changed");
            foreach (var item in preview.Equipment.Selected!.Items)
                if (item.ExclusiveStockKey is { } key && !exclusive.Add(key))
                    return Result<GenerationRebuiltSelection>.Fail("generation_replay_exclusive_conflict");
            candidates.Add(new(entry, preview));
        }
        return Result<GenerationRebuiltSelection>.Success(new(document, candidates.AsReadOnly()));
    }
}

internal sealed record GenerationRebuiltCandidate(GenerationReplayEntry Entry, CandidateBuildPreview Preview);
internal sealed record GenerationRebuiltSelection(GenerationDraftDocument Document, IReadOnlyList<GenerationRebuiltCandidate> Candidates);
