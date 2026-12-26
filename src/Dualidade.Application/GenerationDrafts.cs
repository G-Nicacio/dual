using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Application;

// Internal server handoff. This document is never a canonical sheet, evidence or a client DTO.
public sealed record GenerationDraftWrite(Guid DraftId, long ExpectedRevision, long ExpectedCampaignRevision,
    int SchemaVersion, string SnapshotJson)
{
    public override string ToString() => "GenerationDraftWrite (private)";
}

public sealed record GenerationDraftDocument(Guid CampaignId, Guid DraftId, long Revision, long CampaignRevision,
    Guid UpdatedBy, int SchemaVersion, string SnapshotJson, string SnapshotHash)
{
    public override string ToString() => "GenerationDraftDocument (private)";
}

public sealed record GenerationDraftRead(GenerationDraftDocument Document, long CurrentCampaignRevision)
{
    public bool RequiresRevalidation => Document.CampaignRevision != CurrentCampaignRevision;
    public override string ToString() => "GenerationDraftRead (private)";
}

public interface IGenerationDraftTransaction : IAsyncDisposable
{
    CampaignState State { get; }
    Task<GenerationDraftDocument?> ReadLatest(Guid draft, CancellationToken ct);
    Task<GenerationDraftDocument?> ReadRevision(Guid draft, long revision, CancellationToken ct);
    // A última versão de cada ID, seja qual for o formato dela. Com inside, IDs com alguma versão num dos formatos; sem, IDs com alguma fora deles.
    // Um ID cuja última versão é de outro formato continua na página, para ser contado como ilegível e nunca trocado por uma versão antiga.
    Task<GenerationDraftDocument[]> ReadLatestPage(Guid? after, int limit, int[] formats, bool inside, CancellationToken ct);
    Task Append(GenerationDraftDocument document, CancellationToken ct);
    Task<string[]> ConfirmedCandidates(Guid draft, CancellationToken ct);
}

public interface IGenerationDraftStore
{
    Task<IGenerationDraftTransaction> BeginDraft(Guid campaign, CancellationToken ct);
}

// Only authenticated server callers may supply an actor and a server-produced snapshot.
// No HTTP binding: rehydration and canonical confirmation require separate authoritative validation.
// schemaVersion separa as famílias de documento que dividem a tabela: um rascunho nunca é lido nem gravado como template, nem o contrário.
public sealed class GenerationDraftService(IGenerationDraftStore store, int schemaVersion = GenerationDraftService.CurrentSchemaVersion)
{
    public const int CurrentSchemaVersion = 1;
    public const int MaximumSnapshotBytes = 1_048_576;
    // Bibliotecas que dividem a tabela. Tudo que não é delas pertence à lista de rascunhos, inclusive formato desconhecido.
    private static readonly int[] Libraries = [GenerationTemplates.SchemaVersion, GenerationEquipmentSets.SchemaVersion, GenerationTalentSets.SchemaVersion,
        GenerationNarrativeSets.SchemaVersion, GenerationArchetypes.SchemaVersion];
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static string? Hash(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot) || snapshot.Length > MaximumSnapshotBytes)
            return null;
        try
        {
            var bytes = StrictUtf8.GetBytes(snapshot);
            if (bytes.Length > MaximumSnapshotBytes)
                return null;
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? Convert.ToHexString(SHA256.HashData(bytes)) : null;
        }
        catch (JsonException) { return null; }
        catch (EncoderFallbackException) { return null; }
    }

    internal static bool Valid(GenerationDraftDocument document, Guid campaign, Guid draft, int schemaVersion = CurrentSchemaVersion) =>
        document.CampaignId == campaign && document.DraftId == draft && document.Revision > 0
        && document.CampaignRevision >= 0 && document.SchemaVersion == schemaVersion
        && Hash(document.SnapshotJson) is { } hash && hash == document.SnapshotHash;

    public async Task<Result<GenerationDraftRead>> Read(Guid campaign, UserIdentity actor, Guid draft,
        CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginDraft(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id))
                return Result<GenerationDraftRead>.Fail("not_found");
            var document = await tx.ReadLatest(draft, ct);
            if (document is null)
                return Result<GenerationDraftRead>.Fail("not_found");
            if (!Valid(document, campaign, draft, schemaVersion))
                return Result<GenerationDraftRead>.Fail("generation_draft_integrity_invalid");
            return Result<GenerationDraftRead>.Success(new(document, tx.State.Revision));
        }
        catch (KeyNotFoundException) { return Result<GenerationDraftRead>.Fail("not_found"); }
    }

    // Historical reads and their projection share the campaign lock. They never append.
    internal async Task<Result<T>> ReadRevisionProjected<T>(Guid campaign, UserIdentity actor, Guid draft, long revision,
        long expectedCampaignRevision, Func<IGenerationDraftTransaction, GenerationDraftDocument, Task<Result<T>>> project, CancellationToken ct)
    {
        try
        {
            await using var tx = await store.BeginDraft(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id))
                return Result<T>.Fail("not_found");
            if (draft == Guid.Empty || revision < 1 || expectedCampaignRevision < 0)
                return Result<T>.Fail("invalid_generation_draft");
            if (tx.State.Revision != expectedCampaignRevision)
                return Result<T>.Fail("stale_revision");
            var document = await tx.ReadRevision(draft, revision, ct);
            if (document is null)
                return Result<T>.Fail("not_found");
            if (!Valid(document, campaign, draft, schemaVersion) || document.Revision != revision)
                return Result<T>.Fail("generation_draft_integrity_invalid");
            return await project(tx, document);
        }
        catch (KeyNotFoundException) { return Result<T>.Fail("not_found"); }
    }

    // Projection runs under the same campaign lock as authorization. The cursor advances over
    // scanned documents, even when one of them cannot be read; the projection receives how many.
    internal async Task<Result<T>> ListProjected<T>(Guid campaign, UserIdentity actor, Guid? after, int limit,
        Func<IGenerationDraftTransaction, GenerationDraftDocument[], int, Guid?, Task<T>> project, CancellationToken ct)
    {
        try
        {
            await using var tx = await store.BeginDraft(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id))
                return Result<T>.Fail("not_found");
            if (limit is < 1 or > 20 || after == Guid.Empty)
                return Result<T>.Fail("invalid_generation_draft_page");
            var library = Libraries.Contains(schemaVersion);
            var rows = await tx.ReadLatestPage(after, limit + 1, library ? [schemaVersion] : Libraries, library, ct);
            var scanned = rows.Take(limit).ToArray();
            Guid? next = rows.Length > limit ? scanned[^1].DraftId : null;
            var valid = scanned.Where(row => Valid(row, campaign, row.DraftId, schemaVersion)).ToArray();
            return Result<T>.Success(await project(tx, valid, scanned.Length - valid.Length, next));
        }
        catch (KeyNotFoundException) { return Result<T>.Fail("not_found"); }
    }

    public Task<Result<GenerationDraftRead>> Save(Guid campaign, UserIdentity actor, GenerationDraftWrite input,
        CancellationToken ct = default) => SaveCore(campaign, actor, input, null, null, ct);

    internal Task<Result<GenerationDraftRead>> SaveGenerated(Guid campaign, UserIdentity actor, Guid draft, long expectedRevision,
        long expectedCampaignRevision, Func<IGenerationDraftTransaction, GenerationDraftDocument?, Task<Result<string>>> build, Func<GenerationDraftDocument, bool> acceptsPrevious,
        CancellationToken ct) => SaveCore(campaign, actor, new(draft, expectedRevision, expectedCampaignRevision, schemaVersion, ""),
            build, acceptsPrevious, ct);

    private async Task<Result<GenerationDraftRead>> SaveCore(Guid campaign, UserIdentity actor, GenerationDraftWrite input,
        Func<IGenerationDraftTransaction, GenerationDraftDocument?, Task<Result<string>>>? build, Func<GenerationDraftDocument, bool>? acceptsPrevious, CancellationToken ct)
    {
        try
        {
            await using var tx = await store.BeginDraft(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id))
                return Result<GenerationDraftRead>.Fail("not_found");
            if (input.DraftId == Guid.Empty || input.ExpectedRevision < 0 || input.ExpectedRevision == long.MaxValue
                || input.ExpectedCampaignRevision < 0 || input.SchemaVersion != schemaVersion
                || (build is null && Hash(input.SnapshotJson) is null))
                return Result<GenerationDraftRead>.Fail("invalid_generation_draft");
            if (tx.State.Revision != input.ExpectedCampaignRevision)
                return Result<GenerationDraftRead>.Fail("stale_revision");
            var previous = await tx.ReadLatest(input.DraftId, ct);
            if (previous is not null && !Valid(previous, campaign, input.DraftId, schemaVersion))
                return Result<GenerationDraftRead>.Fail("generation_draft_integrity_invalid");
            if (previous is not null && acceptsPrevious is not null && !acceptsPrevious(previous))
                return Result<GenerationDraftRead>.Fail("generation_quick_draft_format_invalid");
            if (build is not null)
            {
                var generated = await build(tx, previous);
                if (!generated.IsSuccess)
                    return Result<GenerationDraftRead>.Fail(generated.Error!);
                input = input with { SnapshotJson = generated.Value! };
            }
            if (Hash(input.SnapshotJson) is not { } hash)
                return Result<GenerationDraftRead>.Fail("invalid_generation_draft");
            // Exact latest-write retry only; neither different content nor another actor is a replay.
            if (previous is not null && previous.Revision == input.ExpectedRevision + 1
                && previous.UpdatedBy == actor.Id && previous.CampaignRevision == input.ExpectedCampaignRevision
                && previous.SnapshotHash == hash && previous.SnapshotJson == input.SnapshotJson)
                return Result<GenerationDraftRead>.Success(new(previous, tx.State.Revision));
            if ((previous?.Revision ?? 0) != input.ExpectedRevision)
                return Result<GenerationDraftRead>.Fail("stale_generation_draft_revision");
            var document = new GenerationDraftDocument(campaign, input.DraftId, input.ExpectedRevision + 1,
                tx.State.Revision, actor.Id, input.SchemaVersion, input.SnapshotJson, hash);
            await tx.Append(document, ct);
            return Result<GenerationDraftRead>.Success(new(document, tx.State.Revision));
        }
        catch (KeyNotFoundException) { return Result<GenerationDraftRead>.Fail("not_found"); }
    }
}
