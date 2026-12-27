using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// A declaration of an already completed conventional acquisition. No route is executed,
// no memory is deleted, and no technique, heart state or command ID is supplied by the client.
public sealed record InitialImmortal(int Slot, string Moment, string Source,
    [property: JsonRequired] decimal AgeAtAcquisition, [property: JsonRequired] bool MemoriesSacrificed);
public sealed record InitialImmortalPlan(InitialImmortal Choice, string Evidence);
public sealed record InitialImmortalAttributes(InitialImmortalPlan Plan, CandidateAttributes Attributes);

public static class InitialImmortalRules
{
    public static bool Valid(InitialImmortal? choice) => choice is not null && choice.Slot is >= 0 and < 20
        && AssetCatalogRules.Text(choice.Moment, 1000) && AssetCatalogRules.Text(choice.Source, 1000)
        && choice.AgeAtAcquisition >= 0 && choice.MemoriesSacrificed;

    private static string Evidence(InitialImmortal choice) => $"G09: historical conventional immortality / {Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(choice)))}";

    public static bool ValidPlan(InitialImmortalPlan? plan) => plan is not null && Valid(plan.Choice)
        && plan.Evidence == Evidence(plan.Choice);

    // Only a trusted caller after GM authorization. The declaration is historical, not proof
    // that an acquisition route is available today. No persisted Innate or ImmortalityState here.
    public static Result<InitialImmortalAttributes> BuildAttributes(CandidateIdentityRequest request,
        InitialImmortal choice, CandidateGeneticsRecipe genetics, GenerationSeed seed, string recipeId,
        IdentitySelection selection, VerifiedCandidateIdentity? originEvidence = null, VerifiedNaturalAttributes? naturals = null)
    {
        if (selection != IdentitySelection.AuthorAssigned)
            return Fail("candidate_exception_outside_ordinary_selection");
        if (!Valid(choice) || request.CandidateId != $"quick-{choice.Slot}")
            return Fail("generation_immortal_invalid_plan");
        if (request.Level is < 1 or > 6)
            return Fail("generation_immortal_level_unsupported");
        if (request.Exceptions != CandidateIdentityException.Immortal || request.Class != CharacterClass.Supernatural
            || !InitialCandidateRelicRules.SupportsOrigin(new(request.Origin, request.Nature, request.Stage, "G09"))
            || originEvidence is { Avatar: not null } or { FirstEcho: not null } or { Immortal: not null } or { Profane: not null }
                or { Innate: not null } or { Relic: not null } or { VerifiedRelicLoss: not null })
            return Fail("generation_immortal_origin_unsupported");
        var basis = CandidateIdentityRules.Resolve(request with
        {
            Class = CharacterClass.Martial,
            Level = 4,
            Exceptions = CandidateIdentityException.None
        }, evidence: originEvidence);
        if (!basis.IsSuccess) return Fail(basis.Error!);
        if (!CandidateIdentityRules.OrdinaryMartialWithoutPowers(basis.Value!, allowHybrid: true,
            allowAdvancedHybrid: true, allowNarrativeUnawareness: true))
            return Fail("generation_immortal_origin_unsupported");
        var plan = new InitialImmortalPlan(choice, Evidence(choice));
        var evidence = (originEvidence ?? new(request.CandidateId, request.Origin, basis.Value!.RealIdentity.Source)) with
        {
            Immortal = plan.Evidence,
            Innate = new(plan.Evidence, ExistsNarratively: true)
        };
        var built = CandidateAttributeGeneration.Build(request, genetics, seed, recipeId, (ulong)choice.Slot, selection, evidence, naturals);
        return built.IsSuccess ? Result<InitialImmortalAttributes>.Success(new(plan, built.Value!)) : Fail(built.Error!);
    }

    // Remove only the prospective condition for general talent eligibility, never for the final identity.
    internal static ResolvedCandidateIdentity WithoutImmortal(ResolvedCandidateIdentity identity) =>
        identity with
        {
            Class = CharacterClass.Martial,
            Level = 4,
            Cap = 4,
            Exceptions = CandidateIdentityException.None,
            Innate = null,
            ImmortalEvidence = null
        };

    internal static bool MatchesPlan(CandidateAttributes attributes, InitialImmortalPlan plan)
    {
        var identity = attributes.Identity;
        return ValidPlan(plan) && attributes.CandidateId == $"quick-{plan.Choice.Slot}"
            && identity.Exceptions == CandidateIdentityException.Immortal && identity.ImmortalEvidence == plan.Evidence
            && identity.Class == CharacterClass.Supernatural && identity.Cap == 6 && identity.Level is >= 1 and <= 6
            && identity.Innate == new CandidateTechniqueFacts(plan.Evidence, ExistsNarratively: true)
            && identity.AvatarEvidence is null && identity.FirstEchoEvidence is null
            && identity.Relic is null && identity.VerifiedRelicLoss is null
            && InitialCandidateRelicRules.SupportsOrigin(identity.RealIdentity)
            && CandidateIdentityRules.OrdinaryMartialWithoutPowers(WithoutImmortal(identity),
                allowHybrid: true, allowAdvancedHybrid: true, allowNarrativeUnawareness: true);
    }

    private static Result<InitialImmortalAttributes> Fail(string error) => Result<InitialImmortalAttributes>.Fail(error);
}
