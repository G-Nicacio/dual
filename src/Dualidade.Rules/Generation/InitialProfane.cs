using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// An explicitly authored transformation and two individual prospective accesses.
// A future trusted caller must verify GM authority before supplying this declaration.
public sealed record InitialProfane(int Slot, string TransformationSource, InitialNarrativeInnate Innate, InitialCandidateRelic Relic);
public sealed record InitialProfanePlan(InitialProfane Choice, InitialCandidateRelicPlan RelicPlan);
public sealed record InitialProfaneAttributes(InitialProfane Choice, InitialCandidateRelicPlan RelicPlan, CandidateAttributes Attributes);

public static class InitialProfaneRules
{
    public static bool Valid(InitialProfane? choice) => choice is not null && choice.Slot is >= 0 and < 20
        && AssetCatalogRules.Text(choice.TransformationSource, 1000)
        && InitialNarrativeInnateRules.Valid(choice.Innate) && choice.Innate.Slot == choice.Slot
        && InitialCandidateRelicRules.Valid(choice.Relic) && choice.Relic.Slot == choice.Slot;

    // Preview foundation only. Neither technique ownership nor the bond exists yet.
    // Do not use this as a persisted access grant or to resolve the unknown racial form.
    public static Result<InitialProfaneAttributes> BuildAttributes(AssetState? assets, CandidateIdentityRequest request,
        InitialProfane choice, CandidateGeneticsRecipe genetics, GenerationSeed seed, string recipeId,
        IdentitySelection selection, VerifiedNaturalAttributes? naturals = null)
    {
        if (selection != IdentitySelection.AuthorAssigned)
            return Fail("candidate_exception_outside_ordinary_selection");
        if (request.Origin != RacialOrigin.Profane || request.Class != CharacterClass.Supernatural
            || request.Level is < 1 or > 6 || request.Exceptions != CandidateIdentityException.None
            || request.Nature is not null || request.Stage is not null)
            return Fail("generation_profane_origin_unsupported");
        if (!Valid(choice) || request.CandidateId != $"quick-{choice.Slot}")
            return Fail("generation_profane_invalid_plan");

        var relic = InitialCandidateRelicRules.Assess(assets, choice.Relic);
        if (!relic.IsSuccess) return Fail(relic.Error!);
        var plan = relic.Value!;
        var evidence = Evidence(request.CandidateId, new(choice, plan));
        var attributes = CandidateAttributeGeneration.Build(request, genetics, seed, recipeId, (ulong)choice.Slot,
            selection, evidence, naturals);
        if (!attributes.IsSuccess) return Fail(attributes.Error!);
        return Result<InitialProfaneAttributes>.Success(new(choice, plan, attributes.Value!));
    }

    // Seal the full authored declaration (including the Inata concept and consent), not only the source label.
    private static VerifiedCandidateIdentity Evidence(string candidateId, InitialProfanePlan plan)
    {
        var choice = plan.Choice;
        var seal = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(choice)));
        return new(candidateId, RacialOrigin.Profane, choice.TransformationSource,
            Innate: new($"G09: authored prospective innate / {seal}", ExistsNarratively: true, LegitimateAccess: true),
            Relic: new($"G09: prospective relic {plan.RelicPlan.Choice.RelicId} / {plan.RelicPlan.Fingerprint}", ExistsNarratively: true, LegitimateAccess: true),
            Profane: choice.TransformationSource);
    }

    internal static bool MatchesPlan(AssetState? assets, CandidateAttributes attributes, InitialProfanePlan plan)
    {
        var identity = attributes.Identity;
        if (!Valid(plan.Choice) || plan.RelicPlan is null || plan.RelicPlan.Choice != plan.Choice.Relic
            || attributes.CandidateId != $"quick-{plan.Choice.Slot}" || identity.Class != CharacterClass.Supernatural
            || identity.Level is < 1 or > 6 || identity.Cap != 6 || identity.Exceptions != CandidateIdentityException.None
            || identity.RealIdentity is not { Origin: RacialOrigin.Profane, Nature: null, Stage: null })
            return false;
        var current = InitialCandidateRelicRules.Assess(assets, plan.Choice.Relic);
        if (!current.IsSuccess || current.Value != plan.RelicPlan)
            return false;
        var request = new CandidateIdentityRequest(attributes.CandidateId, RacialOrigin.Profane, CharacterClass.Supernatural,
            identity.Level, identity.ApparentRace);
        var expected = CandidateIdentityRules.Resolve(request, IdentitySelection.AuthorAssigned, Evidence(attributes.CandidateId, plan));
        return expected.IsSuccess && expected.Value == identity;
    }

    // Pure paired asset registration. The caller must use the freshly materialized sheet and
    // its sealed plan under GM authority and the same transaction as character persistence.
    // Failure returns no asset state; neither the input nor the campaign is mutated.
    public static Result<AssetState> Register(AssetState assets, CandidateAttributes attributes, SheetState sheet, Guid character, string characterName,
        InitialProfanePlan plan, Guid command, decimal at)
    {
        if (!Valid(plan.Choice) || plan.RelicPlan is null || plan.RelicPlan.Choice != plan.Choice.Relic
            || sheet.RacialIdentity != new RacialIdentity(RacialOrigin.Profane, null, null, plan.Choice.TransformationSource)
            || sheet.Level is < 1 or > 6 || sheet.ManagedAccess != new ManagedTechniqueAccess(true, true)
            || SheetRules.Class(sheet) != CharacterClass.Supernatural || SheetRules.Cap(sheet) != 6)
            return Result<AssetState>.Fail("generation_profane_invalid_plan");
        var current = InitialCandidateRelicRules.Assess(assets, plan.Choice.Relic);
        if (!current.IsSuccess) return Result<AssetState>.Fail(current.Error!);
        if (current.Value != plan.RelicPlan) return Result<AssetState>.Fail("generation_relic_plan_changed");
        if (!MatchesPlan(assets, attributes, plan) || attributes.Identity.RealIdentity != sheet.RacialIdentity
            || attributes.Identity.Level != sheet.Level)
            return Result<AssetState>.Fail("generation_profane_invalid_plan");
        var innate = InitialNarrativeInnateRules.Register(assets, character, characterName, plan.Choice.Innate, command, at);
        if (!innate.IsSuccess) return innate;
        return InitialCandidateRelicRules.Register(innate.Value!, character, plan.RelicPlan, command, at);
    }

    private static Result<InitialProfaneAttributes> Fail(string error) => Result<InitialProfaneAttributes>.Fail(error);
}
