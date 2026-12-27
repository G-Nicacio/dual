using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Explicit author declaration, not an acquisition command, aspect or mechanical power.
public sealed record InitialAvatar(int Slot, string Moment, string Source);
public sealed record InitialAvatarPlan(InitialAvatar Choice, AvatarAcquisition ProspectiveAcquisition, InitialCandidateRelicPlan? RelicPlan);
public sealed record InitialAvatarAttributes(InitialAvatar Choice, AvatarAcquisition ProspectiveAcquisition,
    InitialCandidateRelicPlan? RelicPlan, CandidateAttributes Attributes);

public static class InitialAvatarRules
{
    public static bool Valid(InitialAvatar? choice) => choice is not null && choice.Slot is >= 0 and < 20
        && AssetCatalogRules.Text(choice.Moment, 1000) && AssetCatalogRules.Text(choice.Source, 1000);

    // Pure foundation. A future trusted caller must verify the GM and supply a server-owned
    // preview correlation ID. This is not the command ID of a persisted acquisition.
    // No asset writes, automatic grants, or ordinary confirmation/materialization authority.
    public static Result<InitialAvatarAttributes> BuildAttributes(AssetState? assets, CandidateIdentityRequest request,
        InitialAvatar choice, Guid previewId, CandidateGeneticsRecipe genetics, GenerationSeed seed, string recipeId,
        IdentitySelection selection, InitialCandidateRelic? relic = null, VerifiedCandidateIdentity? originEvidence = null,
        VerifiedNaturalAttributes? naturals = null)
    {
        if (selection != IdentitySelection.AuthorAssigned)
            return Fail("candidate_exception_outside_ordinary_selection");
        if (!Valid(choice) || previewId == Guid.Empty || request.CandidateId != $"quick-{choice.Slot}")
            return Fail("generation_avatar_invalid_plan");
        if (request.Exceptions != CandidateIdentityException.Avatar || request.Level < 1
            || !InitialCandidateRelicRules.SupportsOrigin(new(request.Origin, request.Nature, request.Stage, "G09"))
            || !Enum.IsDefined(request.Class))
            return Fail("generation_avatar_origin_unsupported");
        if (originEvidence is { Avatar: not null } or { FirstEcho: not null } or { Immortal: not null } or { Profane: not null })
            return Fail("generation_avatar_origin_unsupported");
        var basis = CandidateIdentityRules.Resolve(request with
        {
            Class = CharacterClass.Martial,
            Level = 4,
            Exceptions = CandidateIdentityException.None
        }, evidence: originEvidence);
        if (!basis.IsSuccess) return Fail(basis.Error!);
        if (!CandidateIdentityRules.OrdinaryMartialWithoutPowers(basis.Value!, allowHybrid: true,
            allowAdvancedHybrid: true, allowNarrativeUnawareness: true))
            return Fail("generation_avatar_origin_unsupported");

        InitialCandidateRelicPlan? plan = null;
        if (request.Class == CharacterClass.Supernatural)
        {
            if (!InitialCandidateRelicRules.Valid(relic) || relic!.Slot != choice.Slot)
                return Fail("generation_avatar_relic_required");
            var assessed = InitialCandidateRelicRules.Assess(assets, relic!);
            if (!assessed.IsSuccess) return Fail(assessed.Error!);
            plan = assessed.Value!;
        }
        else if (relic is not null)
            return Fail("generation_avatar_relic_unexpected");

        var acquisition = new AvatarAcquisition(previewId, choice.Moment, choice.Source);
        var evidence = (originEvidence ?? new(request.CandidateId, request.Origin, basis.Value!.RealIdentity.Source)) with
        {
            Avatar = acquisition,
            Relic = plan is null ? null : ProspectiveFacts(plan)
        };
        var built = CandidateAttributeGeneration.Build(request, genetics, seed, recipeId, (ulong)choice.Slot, selection, evidence, naturals);
        if (!built.IsSuccess) return Fail(built.Error!);
        return Result<InitialAvatarAttributes>.Success(new(choice, acquisition, plan, built.Value!));
    }

    private static CandidateTechniqueFacts ProspectiveFacts(InitialCandidateRelicPlan plan)
    {
        var seal = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(plan.Choice)));
        return new($"G09: prospective avatar relic {plan.Choice.RelicId} / {plan.Fingerprint} / {seal}",
            ExistsNarratively: true, LegitimateAccess: true);
    }

    internal static ResolvedCandidateIdentity WithoutAvatar(ResolvedCandidateIdentity identity) =>
        InitialCandidateRelicRules.WithoutProspectiveRelic(identity) with
        { Exceptions = CandidateIdentityException.None, AvatarEvidence = null };

    // Only a server-reconstructed plan can authorize this context. The correlation remains prospective.
    internal static bool MatchesPlan(AssetState? assets, CandidateAttributes attributes, InitialAvatarPlan plan)
    {
        var identity = attributes.Identity;
        if (!Valid(plan.Choice) || attributes.CandidateId != $"quick-{plan.Choice.Slot}"
            || plan.ProspectiveAcquisition is null || plan.ProspectiveAcquisition.CommandId == Guid.Empty
            || plan.ProspectiveAcquisition.Moment != plan.Choice.Moment || plan.ProspectiveAcquisition.Source != plan.Choice.Source
            || identity.AvatarEvidence != plan.ProspectiveAcquisition || identity.Exceptions != CandidateIdentityException.Avatar
            || identity.Innate is not null || identity.VerifiedRelicLoss is not null
            || !InitialCandidateRelicRules.SupportsOrigin(identity.RealIdentity)
            || !CandidateIdentityRules.OrdinaryMartialWithoutPowers(WithoutAvatar(identity),
                allowHybrid: true, allowAdvancedHybrid: true, allowNarrativeUnawareness: true))
            return false;
        if (identity.Class == CharacterClass.Martial)
            return identity.Cap == 6 && identity.Level is >= 1 and <= 6 && identity.Relic is null && plan.RelicPlan is null;
        if (identity.Class != CharacterClass.Supernatural || identity.Cap != 10 || identity.Level is < 1 or > 10
            || plan.RelicPlan is not { } relic || !InitialCandidateRelicRules.Valid(relic.Choice)
            || relic.Choice.Slot != plan.Choice.Slot || identity.Relic != ProspectiveFacts(relic))
            return false;
        var current = InitialCandidateRelicRules.Assess(assets, relic.Choice);
        return current.IsSuccess && current.Value == relic;
    }

    private static Result<InitialAvatarAttributes> Fail(string error) => Result<InitialAvatarAttributes>.Fail(error);
}
