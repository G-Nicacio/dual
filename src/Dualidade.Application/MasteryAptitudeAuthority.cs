using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Null clears an explicit assignment; absence never implies conventional aptitude.
// With a batch, the single fields stay empty: it only fills what has no record yet, so saving again never redraws.
public sealed record MasteryAptitudeChange(string MasteryId, MasteryLearningAptitude? Aptitude,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MasteryAptitudeBatch? Batch = null);

public static class MasteryAptitudeAuthority
{
    private static bool HasSheet(CampaignState state, Guid character) => character != Guid.Empty
        && state.Characters.Count(c => c.Id == character) == 1 && state.Characters.Any(c => c.Id == character && c.Sheet is not null);

    private static MasteryDefinition? Current(CampaignState state, string id)
    {
        var matches = SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? [])
            .Where(d => d is not null && string.Equals(d.Id, id, StringComparison.Ordinal)).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 80;

    // This is an authenticated GM-only lookup against the supplied server snapshot, not a grant or XP quote.
    public static MasteryLearningAptitude? Resolve(CampaignState state, Guid actor, Guid character, string masteryId)
    {
        if (!AccessPolicy.IsGameMaster(state, actor) || !HasSheet(state, character) || !ValidId(masteryId)
            || Current(state, masteryId) is not { } definition)
            return null;
        var assignments = state.MasteryAptitudes ?? [];
        if (assignments.Any(a => a is null || a.Definition is null)) return null;
        var matches = assignments.Where(a => a.CharacterId == character && a.Definition.Id == masteryId).ToArray();
        return matches.Length == 1 && matches[0].CampaignId == state.Id && matches[0].Definition == definition
            && Enum.IsDefined(matches[0].Aptitude) ? matches[0].Aptitude : null;
    }

    public static Result<CampaignState> Apply(CampaignState state, Guid actor, CampaignCommand command, string? seed = null)
    {
        if (!AccessPolicy.IsMember(state, actor)) return Result<CampaignState>.Fail("not_found");
        if (!AccessPolicy.IsGameMaster(state, actor)) return Result<CampaignState>.Fail("forbidden");
        if (command.CommandId == Guid.Empty || command.TargetId is not { } character || command.MasteryAptitude is not { } change
            || (change.Batch is null ? !ValidId(change.MasteryId) : change.MasteryId != "" || change.Aptitude is not null) || change.Aptitude is { } aptitude && !Enum.IsDefined(aptitude)
            || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Length > 1000
            || command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.SetMasteryAptitude,
                TargetId: character, Reason: command.Reason, MasteryAptitude: change))
            return Result<CampaignState>.Fail("invalid_mastery_aptitude");
        if (command.ExpectedRevision != state.Revision) return Result<CampaignState>.Fail("stale_revision");
        if (!HasSheet(state, character)) return Result<CampaignState>.Fail("invalid_mastery_aptitude_subject");
        if (change.Batch is { } batch) return Fill(state, character, batch, seed);
        var definition = Current(state, change.MasteryId);
        if (change.Aptitude is not null && definition is null) return Result<CampaignState>.Fail("invalid_mastery_aptitude_definition");
        var existing = state.MasteryAptitudes ?? [];
        if (existing.Any(a => a is null || a.Definition is null)) return Result<CampaignState>.Fail("invalid_mastery_aptitude_state");
        var remaining = existing.Where(a => a.CharacterId != character || a.Definition.Id != change.MasteryId).ToList();
        if (change.Aptitude is { } value)
            remaining.Add(new(state.Id, character, definition!, value));
        state = state with { MasteryAptitudes = remaining.Count == 0 ? null : remaining.ToArray() };
        return Result<CampaignState>.Success(change.Aptitude is null ? state : MasteryLearningAwards.Settle(state, character, change.MasteryId));
    }

    private static Result<CampaignState> Fill(CampaignState state, Guid character, MasteryAptitudeBatch batch, string? seed)
    {
        var chosen = batch.Chosen ?? []; var existing = state.MasteryAptitudes ?? [];
        if (existing.Any(a => a is null || a.Definition is null)) return Result<CampaignState>.Fail("invalid_mastery_aptitude_state");
        if (chosen.Length > 1000 || chosen.Any(c => c is null || !ValidId(c.MasteryId) || !Enum.IsDefined(c.Aptitude)) || chosen.Select(c => c.MasteryId).Distinct(StringComparer.Ordinal).Count() != chosen.Length
            || !MasteryAptitudeDraw.ValidWeights(batch.Weights) || batch.Weights is not null && !batch.DrawRemaining || chosen.Length == 0 && !batch.DrawRemaining || batch.DrawRemaining && string.IsNullOrEmpty(seed))
            return Result<CampaignState>.Fail("invalid_mastery_aptitude");
        if (chosen.Any(c => Current(state, c.MasteryId) is null)) return Result<CampaignState>.Fail("invalid_mastery_aptitude_definition");
        var had = existing.Where(a => a.CharacterId == character).Select(a => a.Definition.Id).ToHashSet(StringComparer.Ordinal);
        if (chosen.Any(c => had.Contains(c.MasteryId))) return Result<CampaignState>.Fail("mastery_aptitude_already_set");
        var sheet = state.Characters.Single(c => c.Id == character).Sheet!;
        var missing = batch.DrawRemaining ? MasteryAptitudeDraw.Pertinent(state, sheet).Select(m => m.Id).Where(id => !had.Contains(id) && chosen.All(c => c.MasteryId != id)) : [];
        var added = chosen.Concat(MasteryAptitudeDraw.Draw(missing, batch.Weights, seed ?? "")).ToArray();
        return added.Length == 0 ? Result<CampaignState>.Fail("mastery_aptitude_already_set") : Result<CampaignState>.Success(Assign(state, character, added));
    }
    // Registra e paga o aprendizado que esperava por elas, cada luta uma vez.
    internal static CampaignState Assign(CampaignState state, Guid character, MasteryAptitudeChoice[] added)
    {
        state = state with { MasteryAptitudes = [.. state.MasteryAptitudes ?? [], .. added.Select(a => new MasteryAptitudeAssignment(state.Id, character, Current(state, a.MasteryId)!, a.Aptitude))] };
        return added.Aggregate(state, (next, a) => MasteryLearningAwards.Settle(next, character, a.MasteryId));
    }
}
