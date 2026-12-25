using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialProfaneTests
{
    private static AssetState Assets() => new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
        Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]);
    private static InitialProfane Choice() => new(0, "Transformação atestada pelo mestre: perda da máscara",
        new(0, "Inata própria", "Conceito autoral"), new(0, "relic", "Forma", true, "Consentimento QA"));
    private static CandidateIdentityRequest Request(int level = 1) => new("quick-0", RacialOrigin.Profane, CharacterClass.Supernatural, level, "Aparência autoral");
    private static Result<InitialProfaneAttributes> Build(AssetState? assets, CandidateIdentityRequest request,
        InitialProfane? choice = null, IdentitySelection selection = IdentitySelection.AuthorAssigned) =>
        InitialProfaneRules.BuildAttributes(assets, request, choice ?? Choice(), new(1, FixedEnergyStock: 1000),
            CandidateAttributeGenerationTests.Seed(), "recipe", selection);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void AuthoredProfaneAttributesRequireBothProspectiveAccessesWithoutInventingRacialPowers(int level)
    {
        var assets = Assets();
        var result = Build(assets, Request(level));
        Assert.True(result.IsSuccess, result.Error);
        var built = result.Value!;
        var identity = built.Attributes.Identity;
        Assert.Equal(RacialOrigin.Profane, identity.RealIdentity.Origin);
        Assert.Equal(Choice().TransformationSource, identity.RealIdentity.Source);
        Assert.Null(identity.RealIdentity.Nature);
        Assert.Null(identity.RealIdentity.Stage);
        Assert.Equal("Aparência autoral", identity.ApparentRace);
        Assert.Equal(CharacterClass.Supernatural, identity.Class);
        Assert.Equal(level, identity.Level);
        Assert.Equal(6, identity.Cap);
        Assert.Equal(CandidateIdentityException.None, identity.Exceptions);
        Assert.Equal(new RacialAccessAssessment(RacialForm.Unknown, RacialEligibility.Unknown, RacialEligibility.Unknown,
            RacialEligibility.Unknown, RacialEligibility.Unknown, RacialEligibility.Unknown), identity.RacialAccess);
        Assert.Equal(AscensionBudgetKind.Unknown, identity.AscensionBudget.Kind);
        Assert.Null(identity.AcceptanceCapacities);
        Assert.False(identity.PermanentAssimilation);
        Assert.Null(identity.VerifiedRelicLoss);
        foreach (var facts in new[] { identity.Innate, identity.Relic })
        {
            var technique = Assert.IsType<CandidateTechniqueFacts>(facts);
            Assert.True(technique.ExistsNarratively);
            Assert.True(technique.LegitimateAccess);
            Assert.False(technique.Known);
            Assert.False(technique.CompleteDefinition);
            Assert.False(technique.ImplementedExecutor);
            Assert.False(technique.AutomaticUseAuthorized);
        }
        Assert.Equal(Choice(), built.Choice);
        Assert.Contains(built.RelicPlan.Fingerprint, identity.Relic!.Source);
        Assert.Equal(SheetRules.Budget(level, 1).Attributes, built.Attributes.Budget);
        Assert.Equal(built.Attributes.Budget, built.Attributes.Attributes.Sum(a => a.Allocation.NaturalBudgetCost + a.Allocation.InvestedPoints));
        Assert.Equal(1000m, built.Attributes.EnergyStock.Value);
        var replay = Build(assets, Request(level)).Value!;
        Assert.Equal(built.RelicPlan, replay.RelicPlan);
        Assert.Equal(built.Attributes.Attributes.ToArray(), replay.Attributes.Attributes.ToArray());
        Assert.Null(assets.Bonds);
        Assert.Null(assets.History);
        Assert.Single(assets.Souls!);
        Assert.Single(assets.Techniques!);
        Assert.Single(assets.Ownership!);
    }

    [Fact]
    public void RejectsOrdinarySelectionAndUnsupportedOriginsOrCaps()
    {
        var assets = Assets();
        Assert.Equal("candidate_exception_outside_ordinary_selection", Build(assets, Request(), selection: IdentitySelection.Ordinary).Error);
        foreach (var request in new[] { Request(0), Request(7), Request() with { Class = CharacterClass.Martial },
            Request() with { Origin = RacialOrigin.PureDemon }, Request() with { Exceptions = CandidateIdentityException.FirstEcho },
            Request() with { Nature = RacialEnergyNature.Demonic }, Request() with { Stage = HybridStage.Conflict } })
            Assert.Equal("generation_profane_origin_unsupported", Build(assets, request).Error);
    }

    [Fact]
    public void RejectsMissingAuthorSourceInnateConsentAndMismatchedSlots()
    {
        var assets = Assets();
        var choice = Choice();
        foreach (var invalid in new[] { choice with { TransformationSource = "" }, choice with { Slot = 1 },
            choice with { Innate = choice.Innate with { Concept = "" } }, choice with { Innate = choice.Innate with { Slot = 1 } },
            choice with { Relic = choice.Relic with { Consent = false } }, choice with { Relic = choice.Relic with { Slot = 1 } } })
            Assert.Equal("generation_profane_invalid_plan", Build(assets, Request(), invalid).Error);
        Assert.Null(assets.Bonds);
    }

    [Fact]
    public void ReusesRelicAuthorityAndReconstructsFingerprintWithoutReservation()
    {
        var assets = Assets();
        Assert.Equal("generation_relic_unavailable", Build(null, Request()).Error);
        Assert.Equal("generation_relic_identity_unverified", Build(assets with { Ownership = [] }, Request()).Error);
        var original = Build(assets, Request()).Value!;
        var changed = assets with { Relics = [Assert.Single(assets.Relics!) with { Integrity = 19 }] };
        var revised = Build(changed, Request()).Value!;
        Assert.NotEqual(original.RelicPlan.Fingerprint, revised.RelicPlan.Fingerprint);
        var occupied = InitialCandidateRelicRules.Register(assets, Guid.NewGuid(), original.RelicPlan, Guid.NewGuid(), 0);
        Assert.True(occupied.IsSuccess, occupied.Error);
        Assert.Equal("generation_relic_unavailable", Build(occupied.Value!, Request()).Error);
        Assert.Null(assets.Bonds);
        Assert.Null(assets.History);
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
        var installed = ReviewedStarterTalents.Install(state, Master, "profane talent fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    private static CandidateMasteries BuildMasteries(InitialProfaneAttributes built)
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
    public void ReviewedGeneralTalentsFillProfaneBudgetsOnlyWithBothProspectiveAccesses(int level)
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Request(level)).Value!;
        var mastery = BuildMasteries(built);
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var policies = ReviewedStarterTalents.Policies(state);
        var withoutPlan = CandidateTalentAuthority.Resolve(state, mastery, policies).Value!;
        Assert.DoesNotContain(withoutPlan.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var resolved = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveProfane: plan);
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
        Assert.Single(state.Assets!.Souls!);
        Assert.Single(state.Assets!.Techniques!);
        Assert.Single(state.Assets!.Ownership!);
    }

    [Fact]
    public void ProfaneAuthoritySealsEntireDeclarationAndRequiresCurrentRelic()
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Request(6)).Value!;
        var mastery = BuildMasteries(built);
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveProfane: plan).Value!;
        var alteredChoice = built.Choice with { Innate = built.Choice.Innate with { Concept = "Outro conceito" } };
        var alteredPlan = plan with { Choice = alteredChoice };
        var revisedMastery = BuildMasteries(Build(state.Assets, Request(6), alteredChoice).Value!);
        Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revisedMastery, new(), context).Error);
        foreach (var invalid in new[] { alteredPlan, plan with { Choice = plan.Choice with { Slot = 1 } },
            plan with { Choice = plan.Choice with { TransformationSource = "Outra transformação" } },
            plan with { Choice = plan.Choice with { Relic = plan.Choice.Relic with { PersonalizedForm = "Outra forma" } } },
            plan with { Choice = plan.Choice with { Relic = plan.Choice.Relic with { Consent = false } } } })
            Assert.Equal("candidate_talent_profane_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveProfane: invalid).Error);
        Assert.True(CandidateTalentAuthority.Resolve(state, revisedMastery, policies, prospectiveProfane: alteredPlan).IsSuccess);
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal("candidate_talent_profane_plan_unverified", CandidateTalentAuthority.Resolve(changed, mastery, policies, prospectiveProfane: plan).Error);
        var revised = Build(changed.Assets, Request(6)).Value!;
        var revisedPlan = new InitialProfanePlan(revised.Choice, revised.RelicPlan);
        Assert.Equal("candidate_talent_profane_plan_unverified", CandidateTalentAuthority.Resolve(changed, mastery, policies, prospectiveProfane: revisedPlan).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), plan.RelicPlan, Guid.NewGuid(), 0).Value!;
        Assert.Equal("candidate_talent_profane_plan_unverified", CandidateTalentAuthority.Resolve(state with { Assets = occupied }, mastery, policies, prospectiveProfane: plan).Error);
        Assert.Equal("candidate_talent_relic_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies, plan.RelicPlan).Error);
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void ProspectiveProfaneDoesNotOverridePolicyOrRevokedCatalogAuthorization()
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Request(6)).Value!;
        var mastery = BuildMasteries(built);
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var policies = ReviewedStarterTalents.Policies(state);
        var disabled = policies.Select(p => p with { AllowProspectiveProfane = false }).ToArray();
        var context = CandidateTalentAuthority.Resolve(state, mastery, disabled, prospectiveProfane: plan).Value!;
        Assert.DoesNotContain(context.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        Assert.Null(CandidateTalentGeneration.Build(mastery, new(), context).Build);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        var after = CandidateTalentAuthority.Resolve(revoked, mastery, policies, prospectiveProfane: plan).Value!;
        Assert.DoesNotContain(after.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge && e.Key.Id == "MT07");
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStarterTalents.ChooseRecipe(mastery, after, CandidateAttributeGenerationTests.Seed(), 0).Error);
        Assert.Null(state.Assets!.Bonds);
    }

    private static CandidateBuildPreview MaterializationPreview(CampaignState state, InitialProfaneAttributes built)
    {
        var mastery = BuildMasteries(built);
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var seed = CandidateAttributeGenerationTests.Seed();
        var context = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state), prospectiveProfane: plan).Value!;
        var recipe = ReviewedStarterTalents.ChooseRecipe(mastery, context, seed, 0).Value!;
        var talents = CandidateTalentGeneration.Build(mastery, recipe, context).Build!;
        var foundation = CandidateFoundation.Bind(mastery, talents).Value!;
        var equipment = CandidateEquipmentGeneration.Build(foundation, new([]),
            new(state, "quick-0", "starter-no-equipment", [], [], 2), seed, "starter", 0).Value!;
        var assembled = CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            new(state, "quick-0", "starter-no-capabilities", [], []), seed, "starter", 0);
        Assert.True(assembled.IsSuccess, assembled.Error);
        return assembled.Value!;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void CanonicalProfanePreservesBothAccessesAndFourBudgetsWithoutAssetWrites(int level)
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Request(level)).Value!;
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var preview = MaterializationPreview(state, built);
        Assert.Equal(2, preview.Capabilities.Narrative.Count);
        Assert.All(preview.Capabilities.Narrative, n => Assert.Null(n.Profile));
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0").Error);
        var canonical = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveProfane: plan);
        Assert.True(canonical.IsSuccess, canonical.Error);
        var sheet = canonical.Value!;
        Assert.Equal(new ManagedTechniqueAccess(true, true), sheet.ManagedAccess);
        Assert.Equal(built.Attributes.Identity.RealIdentity, sheet.RacialIdentity);
        Assert.Equal(built.Attributes.Identity.ApparentRace, sheet.Profile.ApparentRace);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet));
        Assert.Equal(6, SheetRules.Cap(sheet));
        Assert.Equal(level, sheet.Level);
        Assert.Equal(preview.Foundation.Spent, SheetRules.Spent(sheet));
        Assert.Equal(preview.Resources.HpMaximum, SheetRules.HpMaximum(sheet));
        Assert.Equal(preview.Resources.Energy, EnergyRules.Derive(sheet).Value);
        Assert.Equal(preview.Resources.CurrentHp, sheet.CurrentHp);
        Assert.Equal(preview.Resources.CurrentEnergy, sheet.CurrentEnergy);
        Assert.Null(sheet.AscensionUsage);
        Assert.Null(sheet.ConventionalAscensionActive);
        Assert.Null(sheet.AcceptanceCapacities);
        Assert.Null(state.Assets!.Bonds);
        Assert.Null(state.Assets!.History);
        Assert.Single(state.Assets!.Souls!);
        Assert.Single(state.Assets!.Techniques!);
        Assert.Single(state.Assets!.Ownership!);
    }

    [Fact]
    public void ProfaneMaterializationRejectsChangedDeclarationMixedAdaptersAndUnavailableRelic()
    {
        var state = ReviewedCampaign();
        var built = Build(state.Assets, Request(6)).Value!;
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var preview = MaterializationPreview(state, built);
        var altered = plan with { Choice = plan.Choice with { Innate = plan.Choice.Innate with { Concept = "Outro conceito" } } };
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveProfane: altered).Error);
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0", initialInnate: plan.Choice.Innate, prospectiveProfane: plan).Error);
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveRelic: plan.RelicPlan, prospectiveProfane: plan).Error);
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, changed, "quick-0", prospectiveProfane: plan).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), plan.RelicPlan, Guid.NewGuid(), 0).Value!;
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state with { Assets = occupied }, "quick-0", prospectiveProfane: plan).Error);
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void ProfanePairedRegistrationPreservesOriginalOwnershipAndCreatesNoExecutors()
    {
        var state = ReviewedCampaign();
        var assets = state.Assets!;
        var built = Build(assets, Request(6)).Value!;
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var preview = MaterializationPreview(state, built);
        var sheet = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveProfane: plan).Value!;
        var character = Guid.NewGuid();
        var command = Guid.NewGuid();
        var registered = InitialProfaneRules.Register(assets, built.Attributes, sheet, character, "Profano QA", plan, command, 0);
        Assert.True(registered.IsSuccess, registered.Error);
        var next = registered.Value!;
        var soul = Assert.Single(next.Souls!, s => s.CharacterId == character);
        var owned = Assert.Single(next.Ownership!, o => o.SoulId == soul.Id);
        var innate = Assert.Single(next.Techniques!, t => t.Id == owned.TechniqueId);
        Assert.Equal(plan.Choice.Innate.Name, innate.Name);
        Assert.Equal(plan.Choice.Innate.Concept, innate.Concept);
        Assert.Equal(plan.Choice.Innate.Description, innate.Description);
        Assert.Equal(plan.Choice.Innate.Limitations, innate.Limitations);
        Assert.Equal(AssetVisibility.MasterOnly, innate.Visibility);
        Assert.Equal(2, next.Souls!.Length);
        Assert.Equal(2, next.Techniques!.Length);
        Assert.Equal(2, next.Ownership!.Length);
        Assert.Contains(Assert.Single(assets.Ownership!), next.Ownership!);
        Assert.Contains(Assert.Single(assets.Souls!), next.Souls!);
        Assert.Contains(Assert.Single(assets.Techniques!), next.Techniques!);
        Assert.Equal(assets.Relics, next.Relics);
        Assert.Equal(assets.Catalog, next.Catalog);
        var bond = Assert.Single(next.Bonds!);
        Assert.Equal(character, bond.BearerId);
        Assert.Equal(plan.Choice.Relic.RelicId, bond.RelicId);
        Assert.Equal(plan.Choice.Relic.PersonalizedForm, bond.PersonalizedForm);
        Assert.True(bond.Consent);
        Assert.False(bond.Release);
        Assert.Empty(bond.ManifestationIds);
        Assert.Equal(4, next.History!.Length);
        Assert.All(next.History!, h => Assert.Equal(command, h.CommandId));
        Assert.Null(assets.Bonds);
        Assert.Null(assets.History);
        Assert.False(InitialProfaneRules.Register(next, built.Attributes, sheet, character, "Profano QA", plan, command, 0).IsSuccess);
    }

    [Fact]
    public void ProfanePairedRegistrationReturnsNoPartialStateOnLateBondConflictOrChangedPlan()
    {
        var state = ReviewedCampaign();
        var assets = state.Assets!;
        var built = Build(assets, Request(6)).Value!;
        var plan = new InitialProfanePlan(built.Choice, built.RelicPlan);
        var preview = MaterializationPreview(state, built);
        var sheet = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveProfane: plan).Value!;
        var character = Guid.NewGuid();
        var command = Guid.NewGuid();
        var altered = plan with { Choice = plan.Choice with { Innate = plan.Choice.Innate with { Concept = "Outro conceito" } } };
        Assert.Equal("generation_profane_invalid_plan", InitialProfaneRules.Register(assets, built.Attributes, sheet, character, "QA", altered, command, 0).Error);
        var before = assets with
        {
            Souls = [.. assets.Souls!, new("other-soul", "Outra alma")],
            Techniques = [.. assets.Techniques!, new("other-tech", "Outra técnica", "Fixture", "", "")],
            Ownership = [.. assets.Ownership!, new("other-tech", "other-soul")],
            Relics = [.. assets.Relics!, Assert.Single(assets.Relics!) with { Id = "other", OriginalSoulId = "other-soul" }],
            Bonds = [new("existing", "other", character, 0, null, "Forma", [], true)]
        };
        Assert.True(InitialNarrativeInnateRules.Register(before, character, "QA", plan.Choice.Innate, command, 0).IsSuccess);
        var result = InitialProfaneRules.Register(before, built.Attributes, sheet, character, "QA", plan, command, 0);
        Assert.Equal("relic_bond_conflict", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(2, before.Souls!.Length);
        Assert.Equal(2, before.Techniques!.Length);
        Assert.Equal(2, before.Ownership!.Length);
        Assert.Single(before.Bonds!);
        Assert.Null(before.History);
        Assert.Null(assets.Bonds);
    }
}
