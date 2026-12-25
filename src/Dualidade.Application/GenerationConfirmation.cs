using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationConfirmedCharacter(string EntryId, string CandidateId, Guid CharacterId);
public sealed record GenerationConfirmationAck(Guid CommandId, Guid DraftId, long DraftRevision, long CampaignRevision,
    GenerationConfirmedCharacter[] Characters)
{
    public override string ToString() => "GenerationConfirmationAck (private)";
}
public sealed record GenerationConfirmationReceipt(string Fingerprint, GenerationConfirmationAck Ack);

public interface IGenerationConfirmationTransaction : IGenerationDraftTransaction
{
    Task<GenerationConfirmationReceipt?> FindConfirmation(Guid actor, Guid commandId, CancellationToken ct);
    Task<bool> CommandAlreadyUsed(Guid actor, Guid commandId, CancellationToken ct);
    // Quais destas concessões já criaram um NPC nesta campanha, em qualquer rascunho.
    Task<Guid[]> UsedNaturalGrants(Guid[] grants, CancellationToken ct);
    Task CommitConfirmation(CampaignState next, Guid actor, GenerationConfirmationReceipt receipt, CancellationToken ct);
}
public interface IGenerationConfirmationStore
{
    Task<IGenerationConfirmationTransaction> BeginConfirmation(Guid campaign, CancellationToken ct);
}

// Internal only. No DI registration or HTTP binding until a production resolver can establish authority.
public sealed class GenerationConfirmationService(IGenerationConfirmationStore store, IGenerationReplayResolver resolver, TimeProvider clock)
{
    public async Task<Result<GenerationConfirmationAck>> Confirm(Guid campaign, UserIdentity actor, Guid commandId,
        GenerationReplaySelection selection, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            var state = tx.State;
            if (!AccessPolicy.IsGameMaster(state, actor.Id))
                return Fail("not_found");
            if (commandId == Guid.Empty || selection.DraftId == Guid.Empty || selection.DraftRevision < 1
                || selection.CampaignRevision < 0 || !GenerationReplayCodec.Digest(selection.SnapshotHash)
                || selection.EntryIds is null || selection.EntryIds.Count == 0
                || selection.EntryIds.Any(id => !GenerationReplayCodec.Identifier(id))
                || selection.EntryIds.Distinct(StringComparer.Ordinal).Count() != selection.EntryIds.Count)
                return Fail("invalid_generation_replay_selection");
            selection = selection with { EntryIds = Array.AsReadOnly(selection.EntryIds.ToArray()) };
            var selectionBytes = JsonSerializer.SerializeToUtf8Bytes(selection);
            // Freeze the optional plan as well: the bytes used for the receipt must describe the applied input.
            if (selection.Placement is not null)
                selection = JsonSerializer.Deserialize<GenerationReplaySelection>(selectionBytes)!;
            var fingerprint = Convert.ToHexString(SHA256.HashData(selectionBytes));
            var prior = await tx.FindConfirmation(actor.Id, commandId, ct);
            if (prior is not null)
                return prior.Fingerprint == fingerprint ? Result<GenerationConfirmationAck>.Success(prior.Ack) : Fail("idempotency_conflict");
            if (await tx.CommandAlreadyUsed(actor.Id, commandId, ct))
                return Fail("idempotency_conflict");
            if (state.Revision == long.MaxValue || !TableRules.SafeBoundary(state))
                return Fail("generation_confirmation_unsafe_boundary");
            var rebuilt = await GenerationDraftReplayService.RebuildLocked(tx, resolver, campaign, actor, selection, ct);
            if (!rebuilt.IsSuccess)
                return Fail(rebuilt.Error!);
            var consumed = (await tx.ConfirmedCandidates(selection.DraftId, ct)).ToHashSet(StringComparer.Ordinal);
            var characters = new List<CharacterRecord>();
            var mapping = new List<GenerationConfirmedCharacter>();
            foreach (var candidate in rebuilt.Value!.Candidates)
            {
                ct.ThrowIfCancellationRequested();
                if (consumed.Contains(candidate.Entry.CandidateId))
                    return Fail("generation_candidate_already_confirmed");
                // Name is part of the selected stored recipe, never accepted as a separate client field.
                if (!candidate.Entry.Recipe.TryGetProperty("Name", out var nameValue) || nameValue.ValueKind != JsonValueKind.String
                    || nameValue.GetString() is not { } name || string.IsNullOrWhiteSpace(name) || name.Length > 100 || name != name.Trim() || name.Any(char.IsControl))
                    return Fail("generation_confirmation_name_required");
                var sheet = CandidateCanonicalSheet.Materialize(candidate.Preview, state, candidate.Entry.CandidateId);
                if (!sheet.IsSuccess)
                    return Fail(sheet.Error!);
                var id = Guid.NewGuid();
                characters.Add(new(id, name, "", "", "", false, null, Sheet: sheet.Value!));
                mapping.Add(new(candidate.Entry.EntryId, candidate.Entry.CandidateId, id));
            }
            var revision = checked(state.Revision + 1);
            var audit = new AuditEntry(Guid.NewGuid(), revision, actor.Id, "ConfirmGeneration", null, clock.GetUtcNow(), Reason: selection.Placement?.Reason, CommandId: commandId);
            var next = state with { Revision = revision, Characters = [.. state.Characters, .. characters], Audit = [.. state.Audit, audit] };
            if (selection.Placement is { } placement)
            {
                var positioned = GenerationPlacement.Apply(next, placement, mapping);
                if (!positioned.IsSuccess)
                    return Fail(positioned.Error!);
                next = ArenaProjection.Refresh(state, CombatProjection.Refresh(state, positioned.Value!));
            }
            var ack = new GenerationConfirmationAck(commandId, selection.DraftId, selection.DraftRevision, revision, mapping.ToArray());
            await tx.CommitConfirmation(next, actor.Id, new(fingerprint, ack), ct);
            return Result<GenerationConfirmationAck>.Success(ack);
        }
        catch (KeyNotFoundException) { return Fail("not_found"); }
    }

    private static Result<GenerationConfirmationAck> Fail(string error) => Result<GenerationConfirmationAck>.Fail(error);
}
