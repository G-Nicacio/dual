using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Trusted server adapter only. It must resolve the pinned profile and evaluate the current canonical
// character without using secret data about other characters. Grants are not client payloads.
public interface IGenerationPowerIndexSource
{
    VerifiedPowerIndexDisclosure? FindDisclosure(CampaignState state, Guid viewer, Guid character, string profileFingerprint);
    Result<PowerIndexAssessment> Evaluate(CampaignState state, CharacterRecord character, string profileFingerprint, PowerIndexContext context);
}

public static class GenerationPowerIndexProjection
{
    private const string NotFound = "not_found";

    private static CharacterRecord? Find(CampaignState state, Guid actor, Guid character) =>
        state.Characters.FirstOrDefault(c => c.Id == character && c.Sheet is not null && AccessPolicy.CanView(state, actor, c));

    private static bool Matches(PowerIndexAssessment assessment, CampaignState state, Guid character,
        string fingerprint, PowerIndexContext context) =>
        assessment.Subject == new PowerIndexSubject(state.Id, state.Revision, character.ToString("D"))
        && assessment.ProfileFingerprint == fingerprint && assessment.Context == context;

    public static Result<PowerIndexAssessment> MasterDetail(CampaignState state, Guid actor, Guid character,
        string profileFingerprint, PowerIndexContext context, IGenerationPowerIndexSource source)
    {
        if (!AccessPolicy.IsGameMaster(state, actor) || Find(state, actor, character) is not { } subject)
            return Result<PowerIndexAssessment>.Fail(NotFound);
        if (!GenerationReplayCodec.Digest(profileFingerprint) || !Enum.IsDefined(context))
            return Result<PowerIndexAssessment>.Fail("invalid_power_index_request");
        var result = source.Evaluate(state, subject, profileFingerprint, context);
        if (!result.IsSuccess)
            return result;
        return result.Value is { } value && Matches(value, state, character, profileFingerprint, context)
            ? result : Result<PowerIndexAssessment>.Fail("power_index_snapshot_mismatch");
    }

    public static Result<PowerIndexPublicSummary> PlayerSummary(CampaignState state, Guid actor, Guid character,
        string profileFingerprint, PowerIndexContext context, IGenerationPowerIndexSource source)
    {
        // A visibility grant alone is never ownership. Temporary loss of tactical control (e.g.
        // Resurgence) does not remove an existing assignment; the disclosure remains explicit.
        if (!AccessPolicy.IsMember(state, actor) || AccessPolicy.IsGameMaster(state, actor)
            || !state.Access.Any(a => a.CharacterId == character && a.UserId == actor && a.Control)
            || Find(state, actor, character) is not { } subject
            || !GenerationReplayCodec.Digest(profileFingerprint) || !Enum.IsDefined(context))
            return Result<PowerIndexPublicSummary>.Fail(NotFound);
        var expected = new PowerIndexSubject(state.Id, state.Revision, character.ToString("D"));
        var grant = source.FindDisclosure(state, actor, character, profileFingerprint);
        if (grant is null || grant.ViewerId != actor || grant.Subject != expected || grant.ProfileFingerprint != profileFingerprint)
            return Result<PowerIndexPublicSummary>.Fail(NotFound);
        var result = source.Evaluate(state, subject, profileFingerprint, context);
        if (!result.IsSuccess || result.Value is not { } value || !Matches(value, state, character, profileFingerprint, context))
            return Result<PowerIndexPublicSummary>.Fail(NotFound);
        var summary = CandidatePowerIndex.DiscloseAggregate(value, actor, grant);
        // Do not expose private evaluator diagnostics, coverage patterns or failure reasons.
        return summary.IsSuccess ? summary : Result<PowerIndexPublicSummary>.Fail(NotFound);
    }
}

// Consume the authorized view under the campaign lock. Consumers must not wait on the network.
// No DI registration or HTTP binding until a production source and grant policy are implemented.
public sealed class GenerationPowerIndexReadService(ICampaignStore store, IGenerationPowerIndexSource source)
{
    public Task<T> WithMasterDetail<T>(Guid campaign, UserIdentity actor, Guid character, string fingerprint,
        PowerIndexContext context, Func<Result<PowerIndexAssessment>, Task<T>> consume, CancellationToken ct = default) =>
        WithLocked(campaign, state => GenerationPowerIndexProjection.MasterDetail(state, actor.Id, character, fingerprint, context, source), consume, ct);

    public Task<T> WithPlayerSummary<T>(Guid campaign, UserIdentity actor, Guid character, string fingerprint,
        PowerIndexContext context, Func<Result<PowerIndexPublicSummary>, Task<T>> consume, CancellationToken ct = default) =>
        WithLocked(campaign, state => GenerationPowerIndexProjection.PlayerSummary(state, actor.Id, character, fingerprint, context, source), consume, ct);

    private async Task<T> WithLocked<TView, T>(Guid campaign, Func<CampaignState, Result<TView>> project,
        Func<Result<TView>, Task<T>> consume, CancellationToken ct)
    {
        ICampaignTransaction tx;
        try { tx = await store.Begin(campaign, ct); }
        catch (KeyNotFoundException) { return await consume(Result<TView>.Fail("not_found")); }
        await using (tx)
        {
            ct.ThrowIfCancellationRequested();
            return await consume(tx.State.Id == campaign ? project(tx.State) : Result<TView>.Fail("not_found"));
        }
    }
}
