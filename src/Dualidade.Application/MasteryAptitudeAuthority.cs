using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Null clears an explicit assignment; absence never implies conventional aptitude.
public sealed record MasteryAptitudeChange(string MasteryId, MasteryLearningAptitude? Aptitude);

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

    public static Result<CampaignState> Apply(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return Result<CampaignState>.Fail("not_found");
        if (!AccessPolicy.IsGameMaster(state, actor)) return Result<CampaignState>.Fail("forbidden");
        if (command.CommandId == Guid.Empty || command.TargetId is not { } character || command.MasteryAptitude is not { } change
            || !ValidId(change.MasteryId) || change.Aptitude is { } aptitude && !Enum.IsDefined(aptitude)
            || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Length > 1000
            || command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.SetMasteryAptitude,
                TargetId: character, Reason: command.Reason, MasteryAptitude: change))
            return Result<CampaignState>.Fail("invalid_mastery_aptitude");
        if (command.ExpectedRevision != state.Revision) return Result<CampaignState>.Fail("stale_revision");
        if (!HasSheet(state, character)) return Result<CampaignState>.Fail("invalid_mastery_aptitude_subject");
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
}
