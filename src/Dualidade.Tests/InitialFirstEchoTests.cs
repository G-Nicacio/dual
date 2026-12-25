using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialFirstEchoTests
{
    private static InitialFirstEcho Choice() => new(0, "Evento anterior à campanha", "Atestação autoral QA");
    private static InitialCandidateRelic Relic() => new(0, "relic", "Forma", true, "Consentimento QA");
    private static AssetState Assets() => new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
        Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]);
    private static CandidateIdentityRequest Request(CharacterClass characterClass = CharacterClass.Martial, int level = 1) =>
        new("quick-0", RacialOrigin.Human, characterClass, level, "Humano", Exceptions: CandidateIdentityException.FirstEcho);

    private static Result<InitialFirstEchoAttributes> Build(CandidateIdentityRequest request, AssetState? assets = null,
        InitialCandidateRelic? relic = null, InitialFirstEcho? choice = null, VerifiedCandidateIdentity? origin = null,
        IdentitySelection selection = IdentitySelection.AuthorAssigned) =>
        InitialFirstEchoRules.BuildAttributes(assets, request, choice ?? Choice(), new(1, FixedEnergyStock: 1000),
            CandidateAttributeGenerationTests.Seed(), "recipe", selection, relic, origin);

    [Theory]
    [InlineData(CharacterClass.Martial, 1, 6)]
    [InlineData(CharacterClass.Martial, 4, 6)]
    [InlineData(CharacterClass.Martial, 5, 6)]
    [InlineData(CharacterClass.Martial, 6, 6)]
    [InlineData(CharacterClass.Supernatural, 1, 10)]
    [InlineData(CharacterClass.Supernatural, 4, 10)]
    [InlineData(CharacterClass.Supernatural, 5, 10)]
    [InlineData(CharacterClass.Supernatural, 6, 10)]
    public void HistoricalEchoPreservesClassAndUsesExistingCap(CharacterClass characterClass, int level, int cap)
    {
        var assets = Assets();
        var relic = characterClass == CharacterClass.Supernatural ? Relic() : null;
        var result = Build(Request(characterClass, level), assets, relic);
        Assert.True(result.IsSuccess, result.Error);
        var built = result.Value!;
        var identity = built.Attributes.Identity;
        Assert.Equal(characterClass, identity.Class);
        Assert.Equal(level, identity.Level);
        Assert.Equal(cap, identity.Cap);
        Assert.Equal(CandidateIdentityException.FirstEcho, identity.Exceptions);
        Assert.Equal(RacialOrigin.Human, identity.RealIdentity.Origin);
        Assert.Null(identity.AvatarEvidence);
        Assert.Null(identity.Innate);
        Assert.Null(identity.VerifiedRelicLoss);
        Assert.Equal(Choice(), built.Choice);
        Assert.Equal(SheetRules.Budget(level).Attributes, built.Attributes.Budget);
        Assert.Equal(built.Attributes.Budget, built.Attributes.Attributes.Sum(a => a.Allocation.NaturalBudgetCost + a.Allocation.InvestedPoints));
        Assert.Equal(1000m, built.Attributes.EnergyStock.Value);
        if (relic is null)
        {
            Assert.Null(built.RelicPlan);
            Assert.Null(identity.Relic);
        }
        else
        {
            Assert.Equal(relic, built.RelicPlan!.Choice);
            Assert.Equal(6, built.RelicPlan!.Cap);
            var facts = Assert.IsType<CandidateTechniqueFacts>(identity.Relic);
            Assert.True(facts.LegitimateAccess);
            Assert.False(facts.Known);
            Assert.False(facts.CompleteDefinition);
            Assert.False(facts.ImplementedExecutor);
            Assert.False(facts.AutomaticUseAuthorized);
        }
        var replay = Build(Request(characterClass, level), assets, relic).Value!;
        Assert.Equal(built.Choice, replay.Choice);
        Assert.Equal(built.RelicPlan, replay.RelicPlan);
        Assert.Equal(built.Attributes.Attributes.ToArray(), replay.Attributes.Attributes.ToArray());
        Assert.Null(assets.Bonds);
        Assert.Null(assets.History);
        Assert.Single(assets.Souls!);
        Assert.Single(assets.Ownership!);
    }

    [Theory]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Conflict)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Coexistence)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Acceptance)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Assimilation)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Unawareness)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Conflict)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Coexistence)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Acceptance)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Assimilation)]
    public void HistoricalEchoPreservesVerifiedHybridStage(RacialEnergyNature nature, HybridStage stage)
    {
        var request = Request(level: 6) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        var origin = new VerifiedCandidateIdentity(request.CandidateId, request.Origin, "stage fixture",
            HybridStage: new(new(request.Origin, nature, stage, "stage fixture"),
                stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var ordinary = CandidateIdentityRules.Resolve(request with { Level = 4, Exceptions = CandidateIdentityException.None }, evidence: origin);
        Assert.True(ordinary.IsSuccess, ordinary.Error);
        foreach (var characterClass in new[] { CharacterClass.Martial, CharacterClass.Supernatural })
        {
            var supernatural = characterClass == CharacterClass.Supernatural;
            var result = Build(request with { Class = characterClass }, Assets(), supernatural ? Relic() : null, origin: origin);
            Assert.True(result.IsSuccess, result.Error);
            var identity = result.Value!.Attributes.Identity;
            Assert.Equal(ordinary.Value!.RealIdentity, identity.RealIdentity);
            Assert.Equal(ordinary.Value!.RacialAccess, identity.RacialAccess);
            Assert.Equal(ordinary.Value!.AscensionBudget, identity.AscensionBudget);
            Assert.Equal(ordinary.Value!.PermanentAssimilation, identity.PermanentAssimilation);
            Assert.Equal(supernatural ? 10 : 6, identity.Cap);
        }
        Assert.Equal("candidate_hybrid_stage_unverified", Build(request).Error);
    }

    [Theory]
    [InlineData(RacialOrigin.PureDemon)]
    [InlineData(RacialOrigin.PureGoddess)]
    public void PureEchoDoesNotInventAnInnateOrRelic(RacialOrigin origin)
    {
        var request = Request(CharacterClass.Supernatural, 6) with { Origin = origin };
        var result = Build(request);
        Assert.True(result.IsSuccess, result.Error);
        var identity = result.Value!.Attributes.Identity;
        Assert.Equal(origin, identity.RealIdentity.Origin);
        Assert.Equal(10, identity.Cap);
        Assert.Equal(new CandidateTechniqueFacts("D09-012", true), identity.Innate);
        Assert.Null(identity.Relic);
        Assert.Null(result.Value!.RelicPlan);
        Assert.Equal("generation_first_echo_origin_unsupported", Build(request with { Class = CharacterClass.Martial }).Error);
        Assert.Equal("generation_first_echo_relic_unexpected", Build(request, Assets(), Relic()).Error);
    }

    [Fact]
    public void HistoricalDeclarationIsRequiredAndCannotEnterOrdinarySelectionOrCombineExceptions()
    {
        Assert.Equal("candidate_exception_outside_ordinary_selection", Build(Request(), selection: IdentitySelection.Ordinary).Error);
        foreach (var choice in new[] { Choice() with { Moment = "" }, Choice() with { Source = "" }, Choice() with { Slot = 1 } })
            Assert.Equal("generation_first_echo_invalid_plan", Build(Request(), choice: choice).Error);
        foreach (var request in new[] { Request() with { Origin = RacialOrigin.Profane },
            Request() with { Exceptions = CandidateIdentityException.None },
            Request() with { Exceptions = CandidateIdentityException.FirstEcho | CandidateIdentityException.Avatar },
            Request() with { Exceptions = CandidateIdentityException.FirstEcho | CandidateIdentityException.Immortal } })
            Assert.Equal("generation_first_echo_origin_unsupported", Build(request).Error);
        var origin = new VerifiedCandidateIdentity("quick-0", RacialOrigin.Human, "fixture", FirstEcho: "old grant");
        Assert.Equal("generation_first_echo_origin_unsupported", Build(Request(), origin: origin).Error);
        Assert.Equal("invalid_candidate_identity_evidence", Build(Request(), origin: origin with { CandidateId = "other", FirstEcho = null }).Error);
        Assert.Equal("generation_first_echo_level_unsupported", Build(Request(level: 7)).Error);
        Assert.Equal("generation_first_echo_level_unsupported", Build(Request(CharacterClass.Supernatural, 10), Assets(), Relic()).Error);
    }

    [Fact]
    public void SupernaturalHumanRequiresCurrentExclusiveRelicWithoutReservation()
    {
        var assets = Assets();
        var request = Request(CharacterClass.Supernatural, 6);
        Assert.Equal("generation_first_echo_relic_required", Build(request).Error);
        Assert.Equal("generation_first_echo_relic_required", Build(request, assets, Relic() with { Consent = false }).Error);
        Assert.Equal("generation_first_echo_relic_unexpected", Build(Request(), assets, Relic()).Error);
        Assert.Equal("generation_relic_identity_unverified", Build(request, assets with { Ownership = [] }, Relic()).Error);
        var original = Build(request, assets, Relic()).Value!.RelicPlan!;
        var changed = assets with { Relics = [Assert.Single(assets.Relics!) with { Integrity = 19 }] };
        Assert.NotEqual(original.Fingerprint, Build(request, changed, Relic()).Value!.RelicPlan!.Fingerprint);
        var occupied = InitialCandidateRelicRules.Register(assets, Guid.NewGuid(), original, Guid.NewGuid(), 0);
        Assert.True(occupied.IsSuccess, occupied.Error);
        Assert.Equal("generation_relic_unavailable", Build(request, occupied.Value!, Relic()).Error);
        Assert.Null(assets.Bonds);
        Assert.Null(assets.History);
    }

    [Fact]
    public void HistoricalEchoUsesPermanentControlWithoutSimulatingCombatOrChangingBalances()
    {
        var request = Request(level: 4);
        var echo = Build(request).Value!.Attributes;
        var seed = CandidateAttributeGenerationTests.Seed();
        var ordinary = CandidateAttributeGeneration.Build(request with { Exceptions = CandidateIdentityException.None },
            new(1, FixedEnergyStock: 1000), seed, "recipe", 0);
        Assert.True(ordinary.IsSuccess, ordinary.Error);
        var normalSkills = CandidateSkillGeneration.Build(ordinary.Value!, new(), seed, "recipe", 0);
        var echoSkills = CandidateSkillGeneration.Build(echo, new(), seed, "recipe", 0);
        Assert.True(normalSkills.IsSuccess, normalSkills.Error);
        Assert.True(echoSkills.IsSuccess, echoSkills.Error);
        var normal = CandidateResourceInitialization.Initialize(normalSkills.Value!, new(), seed, "recipe", 0);
        var historical = CandidateResourceInitialization.Initialize(echoSkills.Value!, new(), seed, "recipe", 0);
        Assert.True(normal.IsSuccess, normal.Error);
        Assert.True(historical.IsSuccess, historical.Error);
        var before = normal.Value!;
        var after = historical.Value!;
        Assert.Equal(1, before.ControlCategory);
        Assert.Equal(.5m, before.Control);
        Assert.Equal(2, after.ControlCategory);
        Assert.Equal(.8m, after.Control);
        Assert.Equal("motor/first-echo", after.ControlSource);
        Assert.Equal(before.HpMaximum, after.HpMaximum);
        Assert.Equal(before.CurrentHp, after.CurrentHp);
        Assert.Equal(before.CurrentEnergy, after.CurrentEnergy);
        Assert.Equal(after.Energy!.Reserve, after.CurrentEnergy);
        Assert.Equal(before.Energy!.Reserve, after.Energy!.Reserve);
        Assert.Equal(.8m, after.Energy!.Control);
        Assert.Empty(after.Conditions);
        Assert.Empty(after.Injuries);
        Assert.Empty(after.InitialState.Health!.Parcels!);
        Assert.Null(after.InitialState.RacialEffects);
        foreach (var category in new[] { 3, 4 })
        {
            var higher = CandidateResourceInitialization.Initialize(echoSkills.Value!, new(), seed, "recipe", 0,
                new("quick-0", "verified higher control", category));
            Assert.True(higher.IsSuccess, higher.Error);
            Assert.Equal(category, higher.Value!.ControlCategory);
            Assert.Equal(EnergyRules.ControlMultiplier(category), higher.Value!.Control);
            Assert.Equal(after.CurrentEnergy, higher.Value!.CurrentEnergy);
        }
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
        var installed = ReviewedStarterTalents.Install(state, Master, "historical echo talent fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    private static CandidateMasteries BuildMasteries(InitialFirstEchoAttributes built)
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

    private static InitialFirstEchoPlan Plan(InitialFirstEchoAttributes built) => new(built.Choice, built.RelicPlan);

    [Theory]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 1)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 2)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 3)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 4)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 5)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 6)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 1)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 2)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 3)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 4)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 5)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 6)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 1)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 2)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 3)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 4)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 5)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 6)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 1)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 2)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 3)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 4)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 5)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 6)]
    public void ReviewedGeneralTalentsFillHistoricalEchoBudgetsOnlyWithVerifiedDeclaration(RacialOrigin origin, CharacterClass characterClass, int level)
    {
        var state = ReviewedCampaign();
        var relic = origin == RacialOrigin.Human && characterClass == CharacterClass.Supernatural ? Relic() : null;
        var built = Build(Request(characterClass, level) with { Origin = origin }, state.Assets, relic).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var withoutPlan = CandidateTalentAuthority.Resolve(state, mastery, policies).Value!;
        Assert.DoesNotContain(withoutPlan.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveFirstEcho: Plan(built));
        Assert.True(context.IsSuccess, context.Error);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context.Value!).Value!;
        Assert.Equal(24, report.Talents.Count(t => t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        var recipe = ReviewedStarterTalents.ChooseRecipe(mastery, context.Value!, seed, 0);
        Assert.True(recipe.IsSuccess, recipe.Error);
        var result = CandidateTalentGeneration.Build(mastery, recipe.Value!, context.Value!);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        var talents = Assert.IsType<CandidateTalentBuild>(result.Build);
        Assert.Equal(4 * level, talents.Talents.Sum(t => t.Acquisition.Cost));
        Assert.Equal(built.Attributes.Identity, talents.Attributes.Identity);
        var foundation = CandidateFoundation.Bind(mastery, talents);
        Assert.True(foundation.IsSuccess, foundation.Error);
        var budget = SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), foundation.Value!.Spent);
        Assert.Null(state.Assets!.Bonds);
        Assert.Null(state.Assets!.History);
    }

    [Theory]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Assimilation)]
    public void EchoAuthorityRetainsHybridStagePolicy(RacialEnergyNature nature, HybridStage stage)
    {
        var state = ReviewedCampaign();
        var request = Request(CharacterClass.Supernatural, 6) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        var origin = new VerifiedCandidateIdentity(request.CandidateId, request.Origin, "stage fixture",
            HybridStage: new(new(request.Origin, nature, stage, "stage fixture"), stage == HybridStage.Assimilation ? [] : null));
        var built = Build(request, state.Assets, Relic(), origin: origin).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveFirstEcho: Plan(built)).Value!;
        Assert.Equal(24, CandidateTalentEligibility.Inspect(mastery, new(), context).Value!.Talents.Count(t => t.Eligible));
        var disabled = policies.Select(p => p with { AllowNarrativeUnawareness = false, AllowAdvancedHybrid = false }).ToArray();
        var blocked = CandidateTalentAuthority.Resolve(state, mastery, disabled, prospectiveFirstEcho: Plan(built)).Value!;
        Assert.DoesNotContain(blocked.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
    }

    [Fact]
    public void EchoAuthoritySealsMomentSourceAndRelicChoiceAndRevalidatesCurrentAsset()
    {
        var state = ReviewedCampaign();
        var request = Request(CharacterClass.Supernatural, 6);
        var built = Build(request, state.Assets, Relic()).Value!;
        var mastery = BuildMasteries(built);
        var plan = Plan(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveFirstEcho: plan).Value!;
        var changedMoment = Build(request, state.Assets, Relic(), choice: Choice() with { Moment = "Outro momento" }).Value!;
        var changedSource = Build(request, state.Assets, Relic(), choice: Choice() with { Source = "Outra fonte" }).Value!;
        var changedRelic = Build(request, state.Assets, Relic() with { PersonalizedForm = "Outra forma" }).Value!;
        foreach (var altered in new[] { changedMoment, changedSource, changedRelic })
        {
            var revised = BuildMasteries(altered);
            Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revised, new(), context).Error);
            Assert.Equal("candidate_talent_first_echo_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies,
                prospectiveFirstEcho: Plan(altered)).Error);
            Assert.True(CandidateTalentAuthority.Resolve(state, revised, policies, prospectiveFirstEcho: Plan(altered)).IsSuccess);
        }
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal("candidate_talent_first_echo_plan_unverified", CandidateTalentAuthority.Resolve(changed, mastery, policies, prospectiveFirstEcho: plan).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), plan.RelicPlan!, Guid.NewGuid(), 0).Value!;
        Assert.Equal("candidate_talent_first_echo_plan_unverified", CandidateTalentAuthority.Resolve(state with { Assets = occupied }, mastery, policies,
            prospectiveFirstEcho: plan).Error);
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void MartialEchoRequiresExactHistoricalDeclarationAndOptInAndRetainsRevocation()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(level: 6)).Value!;
        var mastery = BuildMasteries(built);
        var plan = Plan(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveFirstEcho: plan).Value!;
        var revised = BuildMasteries(Build(Request(level: 6), choice: Choice() with { Source = "Outra fonte" }).Value!);
        Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revised, new(), context).Error);
        var disabled = policies.Select(p => p with { AllowProspectiveFirstEcho = false }).ToArray();
        var blocked = CandidateTalentAuthority.Resolve(state, mastery, disabled, prospectiveFirstEcho: plan).Value!;
        Assert.DoesNotContain(blocked.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        var after = CandidateTalentAuthority.Resolve(revoked, mastery, policies, prospectiveFirstEcho: plan).Value!;
        Assert.DoesNotContain(after.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge && e.Key.Id == "MT07");
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStarterTalents.ChooseRecipe(mastery, after, CandidateAttributeGenerationTests.Seed(), 0).Error);
    }

    [Fact]
    public void PureEchoStillRequiresPureNarrativeInnateOptIn()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(CharacterClass.Supernatural, 6) with { Origin = RacialOrigin.PureDemon }).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state).Select(p => p with { AllowPureNarrativeInnate = false }).ToArray();
        var blocked = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveFirstEcho: Plan(built)).Value!;
        Assert.DoesNotContain(blocked.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        Assert.Null(built.RelicPlan);
        Assert.False(built.Attributes.Identity.Innate!.ImplementedExecutor);
    }

    private static CandidateBuildPreview MaterializationPreview(CampaignState state, InitialFirstEchoAttributes built,
        VerifiedInitialResources? resources = null)
    {
        var mastery = BuildMasteries(built);
        var seed = CandidateAttributeGenerationTests.Seed();
        var context = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state), prospectiveFirstEcho: Plan(built));
        Assert.True(context.IsSuccess, context.Error);
        var recipe = ReviewedStarterTalents.ChooseRecipe(mastery, context.Value!, seed, 0).Value!;
        var talents = CandidateTalentGeneration.Build(mastery, recipe, context.Value!).Build!;
        var foundation = CandidateFoundation.Bind(mastery, talents).Value!;
        var equipment = CandidateEquipmentGeneration.Build(foundation, new([]),
            new(state, "quick-0", "starter-no-equipment", [], [], 2), seed, "starter", 0).Value!;
        var assembled = CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            new(state, "quick-0", "starter-no-capabilities", [], []), seed, "starter", 0, resources);
        Assert.True(assembled.IsSuccess, assembled.Error);
        return assembled.Value!;
    }

    private static void AssertCanonicalEcho(CampaignState state, InitialFirstEchoAttributes built, CandidateBuildPreview preview)
    {
        var identity = built.Attributes.Identity;
        var pure = identity.RealIdentity.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess;
        var result = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveFirstEcho: Plan(built));
        Assert.True(result.IsSuccess, result.Error);
        var sheet = result.Value!;
        Assert.Equal(new ManagedTechniqueAccess(pure, built.RelicPlan is not null), sheet.ManagedAccess);
        Assert.Equal(identity.Class, SheetRules.Class(sheet));
        Assert.Equal(identity.Cap, SheetRules.Cap(sheet));
        Assert.Equal(identity.Level, sheet.Level);
        Assert.Equal(identity.RealIdentity, sheet.RacialIdentity);
        Assert.Equal(identity.ApparentRace, sheet.Profile.ApparentRace);
        Assert.Equal(preview.Foundation.Spent, SheetRules.Spent(sheet));
        Assert.Equal(preview.Resources.HpMaximum, SheetRules.HpMaximum(sheet));
        Assert.Equal(preview.Resources.Energy, EnergyRules.Derive(sheet).Value);
        Assert.Equal(preview.Resources.CurrentHp, sheet.CurrentHp);
        Assert.Equal(preview.Resources.CurrentEnergy, sheet.CurrentEnergy);
        Assert.Equal(preview.Resources.ControlCategory, EnergyRules.ControlLevel(sheet));
        Assert.True(sheet.Secrets.Access?.FirstEcho == true);
        Assert.False(sheet.Secrets.Access?.Avatar == true);
        Assert.Null(sheet.AvatarAcquisition);
        Assert.Equal("", sheet.Secrets.AvatarAspect);
        Assert.Null(sheet.History);
        Assert.Null(sheet.Resources!.RacialEffects);
        Assert.False(sheet.Resources!.PaidThisRound);
        Assert.False(sheet.Resources!.ActedThisRound);
        Assert.Equal(0, sheet.Resources!.Overload);
        Assert.Empty(sheet.Resources!.Health!.Parcels!);
        Assert.Empty(sheet.Resources!.Health!.Injuries!);
        Assert.Null(SheetRules.Project(sheet, false).Private);
        Assert.True(SheetRules.Project(sheet, true).Private!.Secrets.Access?.FirstEcho == true);
        Assert.Null(state.Assets!.Bonds);
        Assert.Null(state.Assets!.History);
        Assert.Single(state.Assets!.Souls!);
        Assert.Single(state.Assets!.Techniques!);
        Assert.Single(state.Assets!.Ownership!);
    }

    [Theory]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 1)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 2)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 3)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 4)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 5)]
    [InlineData(RacialOrigin.Human, CharacterClass.Martial, 6)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 1)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 2)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 3)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 4)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 5)]
    [InlineData(RacialOrigin.Human, CharacterClass.Supernatural, 6)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 1)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 2)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 3)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 4)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 5)]
    [InlineData(RacialOrigin.PureDemon, CharacterClass.Supernatural, 6)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 1)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 2)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 3)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 4)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 5)]
    [InlineData(RacialOrigin.PureGoddess, CharacterClass.Supernatural, 6)]
    public void CanonicalFirstEchoPreservesFourBudgetsWithoutSimulatingCombat(RacialOrigin origin, CharacterClass characterClass, int level)
    {
        var state = ReviewedCampaign();
        var relic = origin == RacialOrigin.Human && characterClass == CharacterClass.Supernatural ? Relic() : null;
        var built = Build(Request(characterClass, level) with { Origin = origin }, state.Assets, relic).Value!;
        var preview = MaterializationPreview(state, built);
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0").Error);
        AssertCanonicalEcho(state, built, preview);
    }

    [Theory]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Unawareness, CharacterClass.Supernatural)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Assimilation, CharacterClass.Martial)]
    public void CanonicalFirstEchoPreservesVerifiedHybridIdentity(RacialEnergyNature nature, HybridStage stage, CharacterClass characterClass)
    {
        var state = ReviewedCampaign();
        var request = Request(characterClass, 6) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        var origin = new VerifiedCandidateIdentity(request.CandidateId, request.Origin, "stage fixture",
            HybridStage: new(new(request.Origin, nature, stage, "stage fixture"), stage == HybridStage.Assimilation ? [] : null));
        var built = Build(request, state.Assets, characterClass == CharacterClass.Supernatural ? Relic() : null, origin: origin).Value!;
        AssertCanonicalEcho(state, built, MaterializationPreview(state, built));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void CanonicalFirstEchoEnforcesHistoricalControlFloorWithoutPromotingHigherControl(int category)
    {
        var state = ReviewedCampaign();
        var built = Build(Request(level: 6)).Value!;
        var preview = MaterializationPreview(state, built, new("quick-0", "verified control fixture", category));
        Assert.Equal(category, preview.Resources.ControlCategory);
        if (category == 1)
        {
            Assert.Equal("generation_materialization_first_echo_control_invalid",
                CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveFirstEcho: Plan(built)).Error);
            return;
        }
        AssertCanonicalEcho(state, built, preview);
        Assert.Equal(EnergyRules.ControlMultiplier(category), preview.Resources.Control);
    }

    [Fact]
    public void CanonicalFirstEchoRejectsChangedDeclarationMixedAdaptersAndRevokedAuthority()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(CharacterClass.Supernatural, 6), state.Assets, Relic()).Value!;
        var plan = Plan(built);
        var preview = MaterializationPreview(state, built);
        const string error = "generation_materialization_unsupported";
        var altered = plan with { Choice = plan.Choice with { Moment = "Outro momento" } };
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveFirstEcho: altered).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveRelic: plan.RelicPlan, prospectiveFirstEcho: plan).Error);
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, changed, "quick-0", prospectiveFirstEcho: plan).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), plan.RelicPlan!, Guid.NewGuid(), 0).Value!;
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state with { Assets = occupied }, "quick-0", prospectiveFirstEcho: plan).Error);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        Assert.Equal("generation_materialization_talent_changed",
            CandidateCanonicalSheet.Materialize(preview, revoked, "quick-0", prospectiveFirstEcho: plan).Error);
        Assert.Null(state.Assets!.Bonds);
    }

}
