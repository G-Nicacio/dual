using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record PowerIndexDisclosureChange(string ProfileFingerprint, bool Enabled);

// Persistent opt-in is scoped to a versioned profile (whose digest includes its context).
// The verified grant for evaluation is derived from the currently locked snapshot, never the client.
public static class GenerationPowerIndexDisclosures
{
    private static bool Assigned(CampaignState state, Guid user, Guid character) =>
        state.Members.Any(m => m.UserId == user && m.Role == CampaignRole.Player)
        && !AccessPolicy.IsGameMaster(state, user)
        && state.Access.Any(a => a.UserId == user && a.CharacterId == character && a.Control)
        && state.Characters.Any(c => c.Id == character && c.Sheet is not null && AccessPolicy.CanView(state, user, c));

    public static Result<CampaignState> Apply(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor))
            return Result<CampaignState>.Fail("not_found");
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Result<CampaignState>.Fail("forbidden");
        if (command.CommandId == Guid.Empty || command.TargetId is not { } character || command.UserId is not { } user
            || command.PowerIndexDisclosure is not { } change || !GenerationReplayCodec.Digest(change.ProfileFingerprint)
            || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Length > 1000
            || command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.SetPowerIndexDisclosure,
                TargetId: character, UserId: user, Reason: command.Reason, PowerIndexDisclosure: change))
            return Result<CampaignState>.Fail("invalid_power_index_disclosure");
        if (command.ExpectedRevision != state.Revision)
            return Result<CampaignState>.Fail("stale_revision");
        if (change.Enabled && !Assigned(state, user, character))
            return Result<CampaignState>.Fail("invalid_power_index_disclosure_subject");
        var grants = (state.PowerIndexDisclosures ?? []).Where(g => g.CharacterId != character || g.UserId != user
            || g.ProfileFingerprint != change.ProfileFingerprint).ToList();
        if (change.Enabled)
            grants.Add(new(character, user, change.ProfileFingerprint));
        return Result<CampaignState>.Success(state with { PowerIndexDisclosures = grants.Count == 0 ? null : grants.ToArray() });
    }

    public static CampaignState Remove(CampaignState state, Guid user, Guid? character = null)
    {
        if (state.PowerIndexDisclosures is not { } grants)
            return state;
        var remaining = grants.Where(g => g.UserId != user || character is not null && g.CharacterId != character).ToArray();
        return state with { PowerIndexDisclosures = remaining.Length == 0 ? null : remaining };
    }

    public static VerifiedPowerIndexDisclosure? Find(CampaignState state, Guid viewer, Guid character, string fingerprint)
    {
        if (!GenerationReplayCodec.Digest(fingerprint) || !Assigned(state, viewer, character)
            || (state.PowerIndexDisclosures ?? []).Count(g => g.UserId == viewer && g.CharacterId == character && g.ProfileFingerprint == fingerprint) != 1)
            return null;
        return new(viewer, new(state.Id, state.Revision, character.ToString("D")), fingerprint);
    }
}

// This adapter intentionally supplies only persisted authorization. The evaluator is server-owned;
// no real IP profile or metric coverage is invented by this layer.
public interface IGenerationPowerIndexEvaluator
{
    Result<PowerIndexAssessment> Evaluate(CampaignState state, CharacterRecord character, string profileFingerprint, PowerIndexContext context);
}

public sealed class PersistedGenerationPowerIndexSource(IGenerationPowerIndexEvaluator evaluator) : IGenerationPowerIndexSource
{
    public VerifiedPowerIndexDisclosure? FindDisclosure(CampaignState state, Guid viewer, Guid character, string profileFingerprint) =>
        GenerationPowerIndexDisclosures.Find(state, viewer, character, profileFingerprint);

    public Result<PowerIndexAssessment> Evaluate(CampaignState state, CharacterRecord character, string profileFingerprint, PowerIndexContext context) =>
        evaluator.Evaluate(state, character, profileFingerprint, context);
}
