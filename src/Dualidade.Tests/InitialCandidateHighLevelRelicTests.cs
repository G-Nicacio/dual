using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialCandidateHighLevelRelicTests
{
    private static AssetState Assets() => new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
        Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]);
    private static InitialCandidateRelic Choice() => new(0, "relic", "Forma", true, "Consentimento QA");
    private static CandidateIdentityRequest Human(int level = 5) => new("quick-0", RacialOrigin.Human, CharacterClass.Supernatural, level, "Humano");
    private static Result<InitialCandidateRelicAttributes> Build(AssetState? assets, CandidateIdentityRequest request,
        InitialCandidateRelic? choice = null, VerifiedCandidateIdentity? evidence = null) =>
        InitialCandidateRelicRules.BuildHighLevelAttributes(assets, request, choice ?? Choice(), new(1, FixedEnergyStock: 1000),
            CandidateAttributeGenerationTests.Seed(), "recipe", evidence);

    [Theory]
    [InlineData(5, null, null)]
    [InlineData(6, null, null)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Conflict)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Coexistence)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Acceptance)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Assimilation)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Unawareness)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Conflict)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Coexistence)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Acceptance)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Assimilation)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Conflict)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Coexistence)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Acceptance)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Assimilation)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Unawareness)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Conflict)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Coexistence)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Acceptance)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Assimilation)]
    public void HighLevelAttributesRequireAnIndividualPlanAndPreserveRacialBasis(int level, RacialEnergyNature? nature, HybridStage? stage)
    {
        var request = nature is null ? Human(level) : Human(level) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        VerifiedCandidateIdentity? evidence = nature is null ? null : new(request.CandidateId, request.Origin, "Fixture",
            HybridStage: new(new(request.Origin, nature, stage, "Fixture"), stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var basis = CandidateIdentityRules.Resolve(request with { Class = CharacterClass.Martial, Level = 4 }, evidence: evidence).Value!;
        var assets = Assets();
        var result = Build(assets, request, evidence: evidence);
        Assert.True(result.IsSuccess, result.Error);
        var built = result.Value!;
        var identity = built.Attributes.Identity;
        Assert.Equal(level, identity.Level);
        Assert.Equal(CharacterClass.Supernatural, identity.Class);
        Assert.Equal(6, identity.Cap);
        Assert.Equal(basis.RealIdentity, identity.RealIdentity);
        Assert.Equal(basis.RacialAccess, identity.RacialAccess);
        Assert.Equal(basis.AscensionBudget, identity.AscensionBudget);
        Assert.Equal(basis.PermanentAssimilation, identity.PermanentAssimilation);
        Assert.Equal(basis.AcceptanceCapacities?.ToArray(), identity.AcceptanceCapacities?.ToArray());
        Assert.Null(identity.Innate);
        Assert.Null(identity.VerifiedRelicLoss);
        Assert.Equal(CandidateIdentityException.None, identity.Exceptions);
        var relic = Assert.IsType<CandidateTechniqueFacts>(identity.Relic);
        Assert.True(relic.ExistsNarratively);
        Assert.True(relic.LegitimateAccess);
        Assert.False(relic.Known);
        Assert.False(relic.CompleteDefinition);
        Assert.False(relic.ImplementedExecutor);
        Assert.False(relic.AutomaticUseAuthorized);
        Assert.Contains(built.Plan.Fingerprint, relic.Source);
        Assert.Equal(Choice(), built.Plan.Choice);
        Assert.Equal(SheetRules.Budget(level, 1).Attributes, built.Attributes.Budget);
        Assert.Equal(built.Attributes.Budget, built.Attributes.Attributes.Sum(a => a.Allocation.NaturalBudgetCost + a.Allocation.InvestedPoints));
        Assert.Equal(1000m, built.Attributes.EnergyStock.Value);
        var repeated = Build(assets, request, evidence: evidence).Value!;
        Assert.Equal(built.Plan, repeated.Plan);
        Assert.Equal(built.Attributes.Attributes.ToArray(), repeated.Attributes.Attributes.ToArray());
        Assert.Null(assets.Bonds);
        Assert.Null(assets.History);
        Assert.Single(assets.Ownership!);
    }

    [Fact]
    public void RejectsAbsentRelicConsentWrongSlotAndUnsupportedIdentity()
    {
        var assets = Assets();
        Assert.Equal("generation_relic_unavailable", Build(null, Human()).Error);
        Assert.Equal("generation_relic_invalid_plan", Build(assets, Human(), Choice() with { Consent = false }).Error);
        Assert.Equal("generation_relic_invalid_plan", Build(assets, Human(), Choice() with { Slot = 1 }).Error);
        Assert.Equal("generation_relic_origin_unsupported", Build(assets, Human(4)).Error);
        Assert.Equal("generation_relic_origin_unsupported", Build(assets, Human(7)).Error);
        Assert.Equal("generation_relic_origin_unsupported", Build(assets, Human() with { Class = CharacterClass.Martial }).Error);
        Assert.Equal("generation_relic_origin_unsupported", Build(assets, Human() with { Origin = RacialOrigin.Profane }).Error);
        Assert.Equal("generation_relic_origin_unsupported", Build(assets, Human() with { Exceptions = CandidateIdentityException.FirstEcho }).Error);
        Assert.Equal("candidate_hybrid_stage_unverified", Build(assets, Human() with
        {
            Origin = RacialOrigin.Hybrid,
            Nature = RacialEnergyNature.Divine,
            Stage = HybridStage.Acceptance
        }).Error);
        var fake = new VerifiedCandidateIdentity("quick-0", RacialOrigin.Human, "Fixture", VerifiedRelicLoss: "Histórico não pertence ao recorte");
        Assert.False(Build(assets, Human(), evidence: fake).IsSuccess);
        Assert.Equal("generation_relic_identity_unverified", Build(assets with { Ownership = [] }, Human()).Error);
        Assert.Null(assets.Bonds);
    }

    [Fact]
    public void ReassessesChangedAndOccupiedRelicsWithoutReservingThem()
    {
        var assets = Assets();
        var original = Build(assets, Human()).Value!;
        var changed = assets with { Relics = [Assert.Single(assets.Relics!) with { Integrity = 19 }] };
        var revised = Build(changed, Human()).Value!;
        Assert.NotEqual(original.Plan.Fingerprint, revised.Plan.Fingerprint);
        Assert.Equal(original.Attributes.Attributes.ToArray(), revised.Attributes.Attributes.ToArray());
        var occupied = InitialCandidateRelicRules.Register(assets, Guid.NewGuid(), original.Plan, Guid.NewGuid(), 0);
        Assert.True(occupied.IsSuccess, occupied.Error);
        Assert.Equal("generation_relic_unavailable", Build(occupied.Value!, Human()).Error);
        Assert.Equal("generation_relic_plan_changed", InitialCandidateRelicRules.Register(changed, Guid.NewGuid(), original.Plan, Guid.NewGuid(), 0).Error);
        Assert.Null(assets.Bonds);
    }

    private static readonly Guid Master = Guid.NewGuid();

    private static CampaignState ReviewedCampaign()
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            Assets = Assets(),
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "relic talent fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    private static CandidateMasteries BuildMasteries(InitialCandidateRelicAttributes built)
    {
        var seed = CandidateAttributeGenerationTests.Seed();
        var skills = CandidateSkillGeneration.Build(built.Attributes, new(), seed, "recipe", 0);
        Assert.True(skills.IsSuccess, skills.Error);
        var groups = SheetCatalog.Masteries.Where(m => m.Conventional)
            .Select(m => new VerifiedMasteryGroup(m, m.Source, true, true)).ToArray();
        var result = CandidateMasteryGeneration.Build(skills.Value!, new(), new("quick-0", groups), seed, "recipe", 0);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Theory]
    [InlineData(5, null, null)]
    [InlineData(6, null, null)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Conflict)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Coexistence)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Acceptance)]
    [InlineData(5, RacialEnergyNature.Demonic, HybridStage.Assimilation)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Unawareness)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Conflict)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Coexistence)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Acceptance)]
    [InlineData(5, RacialEnergyNature.Divine, HybridStage.Assimilation)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Conflict)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Coexistence)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Acceptance)]
    [InlineData(6, RacialEnergyNature.Demonic, HybridStage.Assimilation)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Unawareness)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Conflict)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Coexistence)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Acceptance)]
    [InlineData(6, RacialEnergyNature.Divine, HybridStage.Assimilation)]
    public void ReviewedGeneralTalentsFillHighLevelBudgetsOnlyWithMatchingProspectivePlan(int level, RacialEnergyNature? nature, HybridStage? stage)
    {
        var state = ReviewedCampaign();
        var request = nature is null ? Human(level) : Human(level) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        VerifiedCandidateIdentity? evidence = nature is null ? null : new(request.CandidateId, request.Origin, "Fixture",
            HybridStage: new(new(request.Origin, nature, stage, "Fixture"), stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var planned = Build(state.Assets, request, evidence: evidence);
        Assert.True(planned.IsSuccess, planned.Error);
        var built = planned.Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var withoutPlan = CandidateTalentAuthority.Resolve(state, mastery, policies).Value!;
        Assert.DoesNotContain(withoutPlan.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var resolved = CandidateTalentAuthority.Resolve(state, mastery, policies, built.Plan);
        Assert.True(resolved.IsSuccess, resolved.Error);
        var context = resolved.Value!;
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.Equal(24, report.Talents.Count(t => t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        var recipe = ReviewedStarterTalents.ChooseRecipe(mastery, context, seed, 0);
        Assert.True(recipe.IsSuccess, recipe.Error);
        var replay = ReviewedStarterTalents.ChooseRecipe(mastery, context, seed, 0);
        Assert.Equal(recipe.Value!.Preferences!.Keys.Order(StringComparer.Ordinal).ToArray(), replay.Value!.Preferences!.Keys.Order(StringComparer.Ordinal).ToArray());
        var result = CandidateTalentGeneration.Build(mastery, recipe.Value!, context);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        var talents = Assert.IsType<CandidateTalentBuild>(result.Build);
        Assert.Equal(4 * level, talents.Talents.Sum(t => t.Acquisition.Cost));
        Assert.Equal(built.Attributes.Identity, talents.Attributes.Identity);
        Assert.Equal(built.Attributes.Attributes.ToArray(), talents.Attributes.Attributes.ToArray());
        var foundation = CandidateFoundation.Bind(mastery, talents);
        Assert.True(foundation.IsSuccess, foundation.Error);
        var budget = SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), foundation.Value!.Spent);
        Assert.Null(state.Assets!.Bonds);
        Assert.Null(state.Assets!.History);
        Assert.Single(state.Assets!.Ownership!);
    }

    [Fact]
    public void CanonicalHighRelicRequiresTheCurrentPlanAndNeverRegistersIt()
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Human(6)).Value!;
        var mastery = BuildMasteries(built);
        var seed = CandidateAttributeGenerationTests.Seed();
        var context = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state), built.Plan).Value!;
        var recipe = ReviewedStarterTalents.ChooseRecipe(mastery, context, seed, 0).Value!;
        var talents = CandidateTalentGeneration.Build(mastery, recipe, context).Build!;
        var foundation = CandidateFoundation.Bind(mastery, talents).Value!;
        var equipment = CandidateEquipmentGeneration.Build(foundation, new([]),
            new(state, "quick-0", "starter-no-equipment", [], [], 2), seed, "starter", 0).Value!;
        var assembled = CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            new(state, "quick-0", "starter-no-capabilities", [], []), seed, "starter", 0);
        Assert.True(assembled.IsSuccess, assembled.Error);
        var preview = assembled.Value!;
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0").Error);
        var canonical = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveRelic: built.Plan);
        Assert.True(canonical.IsSuccess, canonical.Error);
        Assert.Equal(new ManagedTechniqueAccess(false, true), canonical.Value!.ManagedAccess);
        Assert.Equal(6, SheetRules.Cap(canonical.Value!));
        Assert.Equal(foundation.Spent, SheetRules.Spent(canonical.Value!));
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, changed, "quick-0", prospectiveRelic: built.Plan).Error);
        Assert.Null(state.Assets!.Bonds);
        Assert.Null(state.Assets!.History);
    }

    [Fact]
    public void TalentAuthorityRequiresCurrentAssetAndBindsContextToProspectiveIdentity()
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Human()).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, built.Plan).Value!;
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        var revised = Build(changed.Assets, Human()).Value!;
        var revisedMastery = BuildMasteries(revised);
        Assert.Equal("candidate_talent_relic_plan_unverified", CandidateTalentAuthority.Resolve(changed, mastery, policies, built.Plan).Error);
        Assert.Equal("candidate_talent_relic_plan_unverified", CandidateTalentAuthority.Resolve(changed, mastery, policies, revised.Plan).Error);
        Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revisedMastery, new(), context).Error);
        Assert.True(CandidateTalentAuthority.Resolve(changed, revisedMastery, policies, revised.Plan).IsSuccess);
        var otherSlot = built.Plan with { Choice = built.Plan.Choice with { Slot = 1 } };
        var noConsent = built.Plan with { Choice = built.Plan.Choice with { Consent = false } };
        Assert.Equal("candidate_talent_relic_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies, otherSlot).Error);
        Assert.Equal("candidate_talent_relic_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies, noConsent).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), built.Plan, Guid.NewGuid(), 0).Value!;
        Assert.Equal("candidate_talent_relic_plan_unverified", CandidateTalentAuthority.Resolve(state with { Assets = occupied }, mastery, policies, built.Plan).Error);
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void ProspectiveRelicDoesNotOverridePolicyOrRevokedCatalogAuthorization()
    {
        var state = ReviewedCampaign();
        var request = Human(6) with { Origin = RacialOrigin.Hybrid, Nature = RacialEnergyNature.Demonic, Stage = HybridStage.Unawareness };
        var evidence = new VerifiedCandidateIdentity(request.CandidateId, request.Origin, "Fixture",
            HybridStage: new(new(request.Origin, request.Nature, request.Stage, "Fixture")));
        var built = Build(state.Assets, request, evidence: evidence).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        foreach (var disabled in new[]
        {
            policies.Select(p => p with { AllowProspectiveRelic = false }).ToArray(),
            policies.Select(p => p with { AllowInactiveHybrid = false }).ToArray(),
            policies.Select(p => p with { AllowNarrativeUnawareness = false }).ToArray()
        })
        {
            var context = CandidateTalentAuthority.Resolve(state, mastery, disabled, built.Plan).Value!;
            Assert.DoesNotContain(context.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
            Assert.Null(CandidateTalentGeneration.Build(mastery, new(), context).Build);
        }
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        var after = CandidateTalentAuthority.Resolve(revoked, mastery, policies, built.Plan).Value!;
        Assert.DoesNotContain(after.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge && e.Key.Id == "MT07");
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStarterTalents.ChooseRecipe(mastery, after, CandidateAttributeGenerationTests.Seed(), 0).Error);
        Assert.Null(state.Assets!.Bonds);
    }
}
