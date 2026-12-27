using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Historical author declaration. Never a combat event, a refund or a Crimson activation.
public sealed record InitialFirstEcho(int Slot, string Moment, string Source);
public sealed record InitialFirstEchoPlan(InitialFirstEcho Choice, InitialCandidateRelicPlan? RelicPlan);
public sealed record InitialFirstEchoAttributes(InitialFirstEcho Choice, InitialCandidateRelicPlan? RelicPlan,
    CandidateAttributes Attributes);

public static class InitialFirstEchoRules
{
    public static bool Valid(InitialFirstEcho? choice) => choice is not null && choice.Slot is >= 0 and < 20
        && AssetCatalogRules.Text(choice.Moment, 1000) && AssetCatalogRules.Text(choice.Source, 1000);

    // Pure foundation. Only a future trusted caller may verify the GM, bind this declaration
    // to a draft and persist it. The existing identity/energy rules interpret the historical flag.
    public static Result<InitialFirstEchoAttributes> BuildAttributes(AssetState? assets, CandidateIdentityRequest request,
        InitialFirstEcho choice, CandidateGeneticsRecipe genetics, GenerationSeed seed, string recipeId,
        IdentitySelection selection, InitialCandidateRelic? relic = null, VerifiedCandidateIdentity? originEvidence = null,
        VerifiedNaturalAttributes? naturals = null)
    {
        if (selection != IdentitySelection.AuthorAssigned)
            return Fail("candidate_exception_outside_ordinary_selection");
        if (!Valid(choice) || request.CandidateId != $"quick-{choice.Slot}")
            return Fail("generation_first_echo_invalid_plan");
        if (request.Exceptions != CandidateIdentityException.FirstEcho || request.Level < 1 || !Enum.IsDefined(request.Class)
            || originEvidence is { Avatar: not null } or { FirstEcho: not null } or { Immortal: not null } or { Profane: not null }
                or { Innate: not null } or { Relic: not null } or { VerifiedRelicLoss: not null })
            return Fail("generation_first_echo_origin_unsupported");
        // O teto é o da classe: 6 para o Marcial e 10 para o Sobrenatural.
        if (request.Level > (request.Class == CharacterClass.Supernatural ? 10 : 6))
            return Fail("generation_first_echo_level_unsupported");

        var pure = request.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess;
        if (!pure && !InitialCandidateRelicRules.SupportsOrigin(new(request.Origin, request.Nature, request.Stage, "G09")))
            return Fail("generation_first_echo_origin_unsupported");
        if (pure && request.Class != CharacterClass.Supernatural)
            return Fail("generation_first_echo_origin_unsupported");
        var basis = CandidateIdentityRules.Resolve(request with
        {
            Class = pure ? CharacterClass.Supernatural : CharacterClass.Martial,
            Level = 4,
            Exceptions = CandidateIdentityException.None
        }, evidence: originEvidence);
        if (!basis.IsSuccess) return Fail(basis.Error!);
        if (pure ? !CandidateIdentityRules.OrdinaryPureWithUndefinedInnate(basis.Value!)
            : !CandidateIdentityRules.OrdinaryMartialWithoutPowers(basis.Value!, allowHybrid: true,
                allowAdvancedHybrid: true, allowNarrativeUnawareness: true))
            return Fail("generation_first_echo_origin_unsupported");

        InitialCandidateRelicPlan? plan = null;
        if (!pure && request.Class == CharacterClass.Supernatural)
        {
            if (!InitialCandidateRelicRules.Valid(relic) || relic!.Slot != choice.Slot)
                return Fail("generation_first_echo_relic_required");
            var assessed = InitialCandidateRelicRules.Assess(assets, relic!);
            if (!assessed.IsSuccess) return Fail(assessed.Error!);
            plan = assessed.Value!;
        }
        else if (relic is not null)
            return Fail("generation_first_echo_relic_unexpected");

        var evidence = (originEvidence ?? new(request.CandidateId, request.Origin, basis.Value!.RealIdentity.Source)) with
        {
            FirstEcho = Evidence(choice),
            Relic = plan is null ? null : ProspectiveFacts(plan)
        };
        var built = CandidateAttributeGeneration.Build(request, genetics, seed, recipeId, (ulong)choice.Slot, selection, evidence, naturals);
        if (!built.IsSuccess) return Fail(built.Error!);
        return Result<InitialFirstEchoAttributes>.Success(new(choice, plan, built.Value!));
    }

    private static string Seal<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));

    private static string Evidence(InitialFirstEcho choice) => $"G09: historical first echo / {Seal(choice)}";

    private static CandidateTechniqueFacts ProspectiveFacts(InitialCandidateRelicPlan plan) =>
        new($"G09: prospective first echo relic {plan.Choice.RelicId} / {plan.Fingerprint} / {Seal(plan.Choice)}",
            ExistsNarratively: true, LegitimateAccess: true);

    internal static ResolvedCandidateIdentity WithoutFirstEcho(ResolvedCandidateIdentity identity) =>
        (identity.RealIdentity.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess
            ? identity with { Level = 4, Cap = 6 }
            : InitialCandidateRelicRules.WithoutProspectiveRelic(identity)) with
        { Exceptions = CandidateIdentityException.None, FirstEchoEvidence = null };

    // A historical flag alone is not a generation entitlement. Require the complete server-replayed declaration.
    internal static bool MatchesPlan(AssetState? assets, CandidateAttributes attributes, InitialFirstEchoPlan plan)
    {
        var identity = attributes.Identity;
        if (!Valid(plan.Choice) || attributes.CandidateId != $"quick-{plan.Choice.Slot}"
            || identity.Exceptions != CandidateIdentityException.FirstEcho || identity.FirstEchoEvidence != Evidence(plan.Choice)
            || identity.AvatarEvidence is not null || identity.VerifiedRelicLoss is not null || identity.Level < 1 || identity.Level > identity.Cap)
            return false;
        var basis = WithoutFirstEcho(identity);
        if (identity.RealIdentity.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess)
            return identity.Class == CharacterClass.Supernatural && identity.Cap == 10 && plan.RelicPlan is null
                && CandidateIdentityRules.OrdinaryPureWithUndefinedInnate(basis);
        if (!InitialCandidateRelicRules.SupportsOrigin(identity.RealIdentity) || identity.Innate is not null
            || !CandidateIdentityRules.OrdinaryMartialWithoutPowers(basis,
                allowHybrid: true, allowAdvancedHybrid: true, allowNarrativeUnawareness: true))
            return false;
        if (identity.Class == CharacterClass.Martial)
            return identity.Cap == 6 && identity.Relic is null && plan.RelicPlan is null;
        if (identity.Class != CharacterClass.Supernatural || identity.Cap != 10 || plan.RelicPlan is not { } relic
            || !InitialCandidateRelicRules.Valid(relic.Choice) || relic.Choice.Slot != plan.Choice.Slot
            || identity.Relic != ProspectiveFacts(relic))
            return false;
        var current = InitialCandidateRelicRules.Assess(assets, relic.Choice);
        return current.IsSuccess && current.Value == relic;
    }

    private static Result<InitialFirstEchoAttributes> Fail(string error) => Result<InitialFirstEchoAttributes>.Fail(error);
}
