using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialImmortalTests
{
    private static InitialImmortal Choice() => new(0, "Aquisição anterior à campanha", "Atestação autoral QA", 5, true);
    private static CandidateIdentityRequest Request(int level = 1) => new("quick-0", RacialOrigin.Human,
        CharacterClass.Supernatural, level, "Humano", Exceptions: CandidateIdentityException.Immortal);
    private static Result<InitialImmortalAttributes> Build(CandidateIdentityRequest request, InitialImmortal? choice = null,
        VerifiedCandidateIdentity? origin = null, IdentitySelection selection = IdentitySelection.AuthorAssigned) =>
        InitialImmortalRules.BuildAttributes(request, choice ?? Choice(), new(1, FixedEnergyStock: 1000),
            CandidateAttributeGenerationTests.Seed(), "recipe", selection, origin);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ConventionalImmortalHasNarrativeInnateAndSupernaturalCapWithoutUnlock(int level)
    {
        var result = Build(Request(level));
        Assert.True(result.IsSuccess, result.Error);
        var built = result.Value!;
        var identity = built.Attributes.Identity;
        Assert.Equal(CharacterClass.Supernatural, identity.Class);
        Assert.Equal(6, identity.Cap);
        Assert.Equal(level, identity.Level);
        Assert.Equal(CandidateIdentityException.Immortal, identity.Exceptions);
        Assert.Equal(RacialOrigin.Human, identity.RealIdentity.Origin);
        Assert.Equal("Humano", identity.ApparentRace);
        Assert.Null(identity.Relic);
        Assert.Null(identity.AvatarEvidence);
        Assert.Null(identity.FirstEchoEvidence);
        Assert.Equal(Choice(), built.Plan.Choice);
        Assert.True(InitialImmortalRules.ValidPlan(built.Plan));
        Assert.Equal(built.Plan.Evidence, identity.ImmortalEvidence);
        Assert.Equal(new CandidateTechniqueFacts(built.Plan.Evidence, ExistsNarratively: true), identity.Innate);
        Assert.Equal(SheetRules.Budget(level).Attributes, built.Attributes.Budget);
        Assert.Equal(built.Attributes.Budget, built.Attributes.Attributes.Sum(a => a.Allocation.NaturalBudgetCost + a.Allocation.InvestedPoints));
        Assert.Equal(1000m, built.Attributes.EnergyStock.Value);
        var replay = Build(Request(level)).Value!;
        Assert.Equal(built.Plan, replay.Plan);
        Assert.Equal(built.Attributes.Attributes.ToArray(), replay.Attributes.Attributes.ToArray());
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
    public void HybridPreservesOriginStageAndRacialAccess(RacialEnergyNature nature, HybridStage stage)
    {
        var request = Request(6) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        var racial = new RacialIdentity(RacialOrigin.Hybrid, nature, stage, "stage fixture");
        var evidence = new VerifiedCandidateIdentity("quick-0", RacialOrigin.Hybrid, "stage fixture",
            HybridStage: new(racial, stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var ordinary = CandidateIdentityRules.Resolve(request with
        {
            Class = CharacterClass.Martial,
            Level = 4,
            Exceptions = CandidateIdentityException.None
        }, evidence: evidence);
        Assert.True(ordinary.IsSuccess, ordinary.Error);
        var result = Build(request, origin: evidence);
        Assert.True(result.IsSuccess, result.Error);
        var identity = result.Value!.Attributes.Identity;
        Assert.Equal(racial, identity.RealIdentity);
        Assert.Equal(ordinary.Value!.RacialAccess, identity.RacialAccess);
        Assert.Equal(ordinary.Value!.AscensionBudget, identity.AscensionBudget);
        Assert.Equal(ordinary.Value!.PermanentAssimilation, identity.PermanentAssimilation);
        Assert.Equal(6, identity.Cap);
        Assert.Equal(CharacterClass.Supernatural, identity.Class);
        Assert.Equal("Humano", identity.ApparentRace);
        Assert.Equal("candidate_hybrid_stage_unverified", Build(request).Error);
    }

    [Fact]
    public void HistoricalDeclarationIsSealedAndRequiresAuthorAssignedIsolatedConventionalIdentity()
    {
        var choice = Choice();
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<InitialImmortal>(
            """{"Slot":0,"Moment":"Aquisição","Source":"Fonte","MemoriesSacrificed":true}"""));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<InitialImmortal>(
            """{"Slot":0,"Moment":"Aquisição","Source":"Fonte","AgeAtAcquisition":0}"""));
        var original = Build(Request()).Value!.Plan;
        foreach (var changed in new[] { choice with { Moment = "Outro momento" }, choice with { Source = "Outra fonte" },
            choice with { AgeAtAcquisition = 0 }, choice with { AgeAtAcquisition = 15 } })
        {
            Assert.False(InitialImmortalRules.ValidPlan(original with { Choice = changed }));
            Assert.NotEqual(original.Evidence, Build(Request(), changed).Value!.Plan.Evidence);
        }
        foreach (var invalid in new[] { choice with { Slot = 1 }, choice with { Moment = "" }, choice with { Source = " " },
            choice with { AgeAtAcquisition = -1 }, choice with { MemoriesSacrificed = false } })
            Assert.Equal("generation_immortal_invalid_plan", Build(Request(), invalid).Error);
        Assert.Equal("candidate_exception_outside_ordinary_selection", Build(Request(), selection: IdentitySelection.Ordinary).Error);
        foreach (var invalid in new[] { Request() with { Class = CharacterClass.Martial },
            Request() with { Origin = RacialOrigin.PureDemon }, Request() with { Origin = RacialOrigin.Profane },
            Request() with { Exceptions = CandidateIdentityException.None },
            Request() with { Exceptions = CandidateIdentityException.Immortal | CandidateIdentityException.Avatar },
            Request() with { Exceptions = CandidateIdentityException.Immortal | CandidateIdentityException.FirstEcho } })
            Assert.Equal("generation_immortal_origin_unsupported", Build(invalid).Error);
        Assert.Equal("generation_immortal_level_unsupported", Build(Request(7)).Error);
        var evidence = new VerifiedCandidateIdentity("quick-0", RacialOrigin.Human, "fixture", Innate: new("fixture", true, LegitimateAccess: true));
        Assert.Equal("generation_immortal_origin_unsupported", Build(Request(), origin: evidence).Error);
    }

    [Fact]
    public void HistoricalImmortalityDoesNotExecuteRegenerationOrChangeEnergyControl()
    {
        var request = Request(4);
        var seed = CandidateAttributeGenerationTests.Seed();
        var ordinary = CandidateAttributeGeneration.Build(request with { Class = CharacterClass.Martial, Exceptions = CandidateIdentityException.None },
            new(1, FixedEnergyStock: 1000), seed, "recipe", 0);
        var immortal = Build(request);
        Assert.True(ordinary.IsSuccess, ordinary.Error);
        Assert.True(immortal.IsSuccess, immortal.Error);
        var normalSkills = CandidateSkillGeneration.Build(ordinary.Value!, new(), seed, "recipe", 0);
        var immortalSkills = CandidateSkillGeneration.Build(immortal.Value!.Attributes, new(), seed, "recipe", 0);
        Assert.True(normalSkills.IsSuccess, normalSkills.Error);
        Assert.True(immortalSkills.IsSuccess, immortalSkills.Error);
        var before = CandidateResourceInitialization.Initialize(normalSkills.Value!, new(), seed, "recipe", 0);
        var after = CandidateResourceInitialization.Initialize(immortalSkills.Value!, new(), seed, "recipe", 0);
        Assert.True(before.IsSuccess, before.Error);
        Assert.True(after.IsSuccess, after.Error);
        var normal = before.Value!;
        var historical = after.Value!;
        Assert.Equal(normal.HpMaximum, historical.HpMaximum);
        Assert.Equal(normal.CurrentHp, historical.CurrentHp);
        Assert.Equal(normal.Energy, historical.Energy);
        Assert.Equal(normal.CurrentEnergy, historical.CurrentEnergy);
        Assert.Equal(1, historical.ControlCategory);
        Assert.Equal(.5m, historical.Control);
        Assert.Equal("motor/conventional-control", historical.ControlSource);
        Assert.Empty(historical.Conditions);
        Assert.Empty(historical.Injuries);
        Assert.Empty(historical.InitialState.Health!.Parcels!);
        Assert.Null(historical.InitialState.RacialEffects);
        var identity = immortal.Value!.Attributes.Identity;
        Assert.False(Assert.IsType<CandidateTechniqueFacts>(identity.Innate).LegitimateAccess);
        Assert.Equal(CharacterClass.Supernatural, identity.Class);
    }

    private static readonly Guid Master = Guid.NewGuid();

    private static CampaignState ReviewedCampaign()
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "historical immortal talent fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    private static CandidateMasteries BuildMasteries(InitialImmortalAttributes built)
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
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ReviewedTalentsFillImmortalBudgetsOnlyWithExactPlan(int level)
    {
        var state = ReviewedCampaign();
        var built = Build(Request(level)).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var withoutPlan = CandidateTalentAuthority.Resolve(state, mastery, policies).Value!;
        Assert.DoesNotContain(withoutPlan.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveImmortal: built.Plan);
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
        Assert.False(talents.Attributes.Identity.Innate!.LegitimateAccess);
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
    public void ImmortalAuthorityRetainsHybridStagePolicy(RacialEnergyNature nature, HybridStage stage)
    {
        var state = ReviewedCampaign();
        var request = Request(6) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        var origin = new VerifiedCandidateIdentity(request.CandidateId, request.Origin, "stage fixture",
            HybridStage: new(new(request.Origin, nature, stage, "stage fixture"),
                stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var built = Build(request, origin: origin).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveImmortal: built.Plan).Value!;
        Assert.Equal(24, CandidateTalentEligibility.Inspect(mastery, new(), context).Value!.Talents.Count(t => t.Eligible));
        var disabled = policies.Select(p => p with
        {
            AllowInactiveHybrid = false,
            AllowAdvancedHybrid = false,
            AllowNarrativeUnawareness = false
        }).ToArray();
        var blocked = CandidateTalentAuthority.Resolve(state, mastery, disabled, prospectiveImmortal: built.Plan).Value!;
        Assert.DoesNotContain(blocked.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
    }

    [Fact]
    public void ImmortalAuthoritySealsFullDeclarationAndRejectsCrossCandidateEvidence()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(6)).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveImmortal: built.Plan).Value!;
        foreach (var choice in new[] { Choice() with { Moment = "Outro momento" }, Choice() with { Source = "Outra fonte" },
            Choice() with { AgeAtAcquisition = 0 }, Choice() with { AgeAtAcquisition = 15 } })
        {
            var revised = Build(Request(6), choice).Value!;
            var revisedMastery = BuildMasteries(revised);
            Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revisedMastery, new(), context).Error);
            Assert.Equal("candidate_talent_immortal_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies,
                prospectiveImmortal: revised.Plan).Error);
            Assert.True(CandidateTalentAuthority.Resolve(state, revisedMastery, policies, prospectiveImmortal: revised.Plan).IsSuccess);
        }
        foreach (var invalid in new[] { built.Plan with { Choice = Choice() with { Slot = 1 } },
            built.Plan with { Choice = Choice() with { MemoriesSacrificed = false } }, built.Plan with { Evidence = "invented" } })
            Assert.Equal("candidate_talent_immortal_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies,
                prospectiveImmortal: invalid).Error);
    }

    [Fact]
    public void ImmortalAuthorityRequiresOptInAndRetainsRevocation()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(6)).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var disabled = policies.Select(p => p with { AllowProspectiveImmortal = false }).ToArray();
        var blocked = CandidateTalentAuthority.Resolve(state, mastery, disabled, prospectiveImmortal: built.Plan).Value!;
        Assert.DoesNotContain(blocked.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        var after = CandidateTalentAuthority.Resolve(revoked, mastery, policies, prospectiveImmortal: built.Plan).Value!;
        Assert.DoesNotContain(after.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge && e.Key.Id == "MT07");
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStarterTalents.ChooseRecipe(mastery, after, CandidateAttributeGenerationTests.Seed(), 0).Error);
    }
    private static InitialNarrativeInnate Innate() => new(0, "Inata reservada", "Conceito autoral");

    private static CandidateBuildPreview MaterializationPreview(CampaignState state, InitialImmortalAttributes built,
        VerifiedInitialResources? resources = null)
    {
        var mastery = BuildMasteries(built);
        var seed = CandidateAttributeGenerationTests.Seed();
        var context = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state), prospectiveImmortal: built.Plan);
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

    private static void AssertCanonicalImmortal(CampaignState state, InitialImmortalAttributes built, CandidateBuildPreview preview)
    {
        var before = JsonSerializer.Serialize(state);
        var identity = built.Attributes.Identity;
        var command = Guid.NewGuid();
        var result = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: Innate(),
            prospectiveImmortal: built.Plan, immortalCommand: command);
        Assert.True(result.IsSuccess, result.Error);
        var sheet = result.Value!;
        var choice = built.Plan.Choice;
        var expected = new ImmortalityState(new(command, choice.Moment, choice.Source, choice.AgeAtAcquisition, choice.MemoriesSacrificed),
            ImmortalHeartState.IntactInBody, ImmortalSurvival.HeartDependent, ImmortalRegeneration.HeartDependent, true);
        Assert.Equal(expected, sheet.Immortality);
        Assert.Equal(new ImmortalityProperties(true, false, true, false, choice.AgeAtAcquisition), ImmortalityRules.Properties(sheet.Immortality!));
        Assert.Equal(new ManagedTechniqueAccess(true, false), sheet.ManagedAccess);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet));
        Assert.Equal(6, SheetRules.Cap(sheet));
        Assert.Equal(identity.Level, sheet.Level);
        Assert.Equal(identity.RealIdentity, sheet.RacialIdentity);
        Assert.Equal(identity.ApparentRace, sheet.Profile.ApparentRace);
        Assert.Equal(preview.Foundation.Spent, SheetRules.Spent(sheet));
        Assert.Equal(preview.Resources.HpMaximum, SheetRules.HpMaximum(sheet));
        Assert.Equal(preview.Resources.Energy, EnergyRules.Derive(sheet).Value);
        Assert.Equal(preview.Resources.CurrentHp, sheet.CurrentHp);
        Assert.Equal(preview.Resources.CurrentEnergy, sheet.CurrentEnergy);
        Assert.Equal(preview.Resources.ControlCategory, EnergyRules.ControlLevel(sheet));
        Assert.False(sheet.Secrets.Access?.FirstEcho == true);
        Assert.False(sheet.Secrets.Access?.Avatar == true);
        Assert.Null(sheet.AvatarAcquisition);
        Assert.Null(sheet.History);
        Assert.Null(sheet.Resources!.RacialEffects);
        Assert.False(sheet.Resources!.PaidThisRound);
        Assert.False(sheet.Resources!.ActedThisRound);
        Assert.Equal(0, sheet.Resources!.Overload);
        Assert.Empty(sheet.Resources!.Health!.Parcels!);
        Assert.Empty(sheet.Resources!.Health!.Injuries!);
        Assert.Null(SheetRules.Project(sheet, false).Private);
        Assert.Equal(expected, SheetRules.Project(sheet, true).Private!.Immortality);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(sheet with { Immortality = null }, false)),
            JsonSerializer.Serialize(SheetRules.Project(sheet, false)));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void CanonicalImmortalPreservesBudgetsAndHistoricalRecord(int level)
    {
        var state = ReviewedCampaign();
        var built = Build(Request(level)).Value!;
        var preview = MaterializationPreview(state, built);
        Assert.Equal(1, preview.Resources.ControlCategory);
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0").Error);
        AssertCanonicalImmortal(state, built, preview);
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
    public void CanonicalImmortalPreservesVerifiedHybridIdentity(RacialEnergyNature nature, HybridStage stage)
    {
        var state = ReviewedCampaign();
        var request = Request(6) with { Origin = RacialOrigin.Hybrid, Nature = nature, Stage = stage };
        var origin = new VerifiedCandidateIdentity(request.CandidateId, request.Origin, "stage fixture",
            HybridStage: new(new(request.Origin, nature, stage, "stage fixture"),
                stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var built = Build(request, origin: origin).Value!;
        AssertCanonicalImmortal(state, built, MaterializationPreview(state, built));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void CanonicalImmortalDoesNotPromoteVerifiedEnergyControl(int category)
    {
        var state = ReviewedCampaign();
        var built = Build(Request(6)).Value!;
        var preview = MaterializationPreview(state, built, new("quick-0", "verified control fixture", category));
        Assert.Equal(category, preview.Resources.ControlCategory);
        Assert.Equal(EnergyRules.ControlMultiplier(category), preview.Resources.Control);
        AssertCanonicalImmortal(state, built, preview);
    }

    [Fact]
    public void CanonicalImmortalRequiresExplicitInnateCommandAndUnchangedDeclaration()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(6)).Value!;
        var preview = MaterializationPreview(state, built);
        var command = Guid.NewGuid();
        const string error = "generation_materialization_unsupported";
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: Innate(),
            prospectiveImmortal: built.Plan).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: Innate(),
            immortalCommand: command).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: Innate(),
            prospectiveImmortal: built.Plan, immortalCommand: Guid.Empty).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0",
            prospectiveImmortal: built.Plan, immortalCommand: command).Error);
        foreach (var invalid in new[] { Innate() with { Slot = 1 }, Innate() with { Name = "" }, Innate() with { Concept = "" } })
            Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: invalid,
                prospectiveImmortal: built.Plan, immortalCommand: command).Error);
        var changed = Build(Request(6), Choice() with { AgeAtAcquisition = 15 }).Value!.Plan;
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: Innate(),
            prospectiveImmortal: changed, immortalCommand: command).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: Innate(),
            prospectiveImmortal: built.Plan, immortalCommand: command, avatarCommand: Guid.NewGuid()).Error);
    }

    [Fact]
    public void CanonicalImmortalRevalidatesRevokedTalentAuthority()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(6)).Value!;
        var preview = MaterializationPreview(state, built);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        Assert.Equal("generation_materialization_talent_changed", CandidateCanonicalSheet.Materialize(preview, revoked, "quick-0",
            initialInnate: Innate(), prospectiveImmortal: built.Plan, immortalCommand: Guid.NewGuid()).Error);
    }

}
