using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialAvatarTests
{
    private static readonly Guid PreviewId = new("00000000-0000-0000-0000-000000000042");
    private static AssetState Assets() => new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
        Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]);
    private static InitialAvatar Choice() => new(0, "Nascimento", "Aquisição autoral atestada");
    private static InitialCandidateRelic Relic() => new(0, "relic", "Forma", true, "Consentimento QA");
    private static CandidateIdentityRequest Request(CharacterClass characterClass = CharacterClass.Martial, int level = 1) =>
        new("quick-0", RacialOrigin.Human, characterClass, level, "Humano", Exceptions: CandidateIdentityException.Avatar);

    private static Result<InitialAvatarAttributes> Build(CandidateIdentityRequest request, AssetState? assets = null,
        InitialCandidateRelic? relic = null, InitialAvatar? choice = null, VerifiedCandidateIdentity? origin = null,
        IdentitySelection selection = IdentitySelection.AuthorAssigned, Guid? preview = null) =>
        InitialAvatarRules.BuildAttributes(assets, request, choice ?? Choice(), preview ?? PreviewId,
            new(1, FixedEnergyStock: 1000), CandidateAttributeGenerationTests.Seed(), "recipe", selection, relic, origin);

    [Theory]
    [InlineData(CharacterClass.Martial, 1, 6)]
    [InlineData(CharacterClass.Martial, 4, 6)]
    [InlineData(CharacterClass.Martial, 5, 6)]
    [InlineData(CharacterClass.Martial, 6, 6)]
    [InlineData(CharacterClass.Supernatural, 1, 10)]
    [InlineData(CharacterClass.Supernatural, 6, 10)]
    [InlineData(CharacterClass.Supernatural, 7, 10)]
    [InlineData(CharacterClass.Supernatural, 10, 10)]
    public void AuthoredAvatarUsesExistingCapsWithoutAutomaticGrants(CharacterClass characterClass, int level, int cap)
    {
        var assets = Assets();
        var request = Request(characterClass, level);
        var relic = characterClass == CharacterClass.Supernatural ? Relic() : null;
        var result = Build(request, assets, relic);
        Assert.True(result.IsSuccess, result.Error);
        var built = result.Value!;
        var identity = built.Attributes.Identity;
        Assert.Equal(characterClass, identity.Class);
        Assert.Equal(level, identity.Level);
        Assert.Equal(cap, identity.Cap);
        Assert.Equal(CandidateIdentityException.Avatar, identity.Exceptions);
        Assert.Equal(RacialOrigin.Human, identity.RealIdentity.Origin);
        Assert.Null(identity.Innate);
        Assert.Null(identity.VerifiedRelicLoss);
        Assert.Equal(new AvatarAcquisition(PreviewId, Choice().Moment, Choice().Source), built.ProspectiveAcquisition);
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
            var facts = Assert.IsType<CandidateTechniqueFacts>(identity.Relic);
            Assert.True(facts.LegitimateAccess);
            Assert.False(facts.Known);
            Assert.False(facts.CompleteDefinition);
            Assert.False(facts.ImplementedExecutor);
            Assert.False(facts.AutomaticUseAuthorized);
        }
        var replay = Build(request, assets, relic).Value!;
        Assert.Equal(built.ProspectiveAcquisition, replay.ProspectiveAcquisition);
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
    public void VerifiedHybridAvatarPreservesTheExistingStageAndForm(RacialEnergyNature nature, HybridStage stage)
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
            var result = Build(request with { Class = characterClass, Level = supernatural ? 10 : 6 }, Assets(),
                supernatural ? Relic() : null, origin: origin);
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

    [Fact]
    public void RejectsOrdinarySelectionIneligibleOriginsAndAdditionalExceptions()
    {
        Assert.Equal("candidate_exception_outside_ordinary_selection", Build(Request(), selection: IdentitySelection.Ordinary).Error);
        foreach (var request in new[] { Request() with { Origin = RacialOrigin.PureDemon }, Request() with { Origin = RacialOrigin.PureGoddess },
            Request() with { Origin = RacialOrigin.Profane }, Request() with { Exceptions = CandidateIdentityException.None },
            Request() with { Exceptions = CandidateIdentityException.Avatar | CandidateIdentityException.FirstEcho },
            Request() with { Exceptions = CandidateIdentityException.Avatar | CandidateIdentityException.Immortal } })
            Assert.Equal("generation_avatar_origin_unsupported", Build(request).Error);
        Assert.Equal("candidate_level_above_cap", Build(Request(level: 7)).Error);
        Assert.Equal("candidate_level_above_cap", Build(Request(CharacterClass.Supernatural, 11), Assets(), Relic()).Error);
    }

    [Fact]
    public void RejectsMissingAcquisitionAndUnexpectedEvidence()
    {
        foreach (var choice in new[] { Choice() with { Moment = "" }, Choice() with { Source = "" }, Choice() with { Slot = 1 } })
            Assert.Equal("generation_avatar_invalid_plan", Build(Request(), choice: choice).Error);
        Assert.Equal("generation_avatar_invalid_plan", Build(Request(), preview: Guid.Empty).Error);
        var origin = new VerifiedCandidateIdentity("quick-0", RacialOrigin.Human, "fixture", FirstEcho: "other grant");
        Assert.Equal("generation_avatar_origin_unsupported", Build(Request(), origin: origin).Error);
        Assert.Equal("invalid_candidate_identity_evidence", Build(Request(), origin: origin with { CandidateId = "other", FirstEcho = null }).Error);
    }

    [Fact]
    public void RequiresCurrentExclusiveRelicForSupernaturalClassWithoutReservation()
    {
        var assets = Assets();
        var request = Request(CharacterClass.Supernatural, 10);
        Assert.Equal("generation_avatar_relic_required", Build(request).Error);
        Assert.Equal("generation_avatar_relic_required", Build(request, assets, Relic() with { Consent = false }).Error);
        Assert.Equal("generation_avatar_relic_unexpected", Build(Request(), assets, Relic()).Error);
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

    private static readonly Guid Master = Guid.NewGuid();

    private static CampaignState ReviewedCampaign()
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            Assets = Assets(),
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "avatar talent fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    private static CandidateMasteries BuildMasteries(InitialAvatarAttributes built)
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

    private static InitialAvatarPlan Plan(InitialAvatarAttributes built) => new(built.Choice, built.ProspectiveAcquisition, built.RelicPlan);

    [Theory]
    [InlineData(CharacterClass.Martial, 1)]
    [InlineData(CharacterClass.Martial, 2)]
    [InlineData(CharacterClass.Martial, 3)]
    [InlineData(CharacterClass.Martial, 4)]
    [InlineData(CharacterClass.Martial, 5)]
    [InlineData(CharacterClass.Martial, 6)]
    [InlineData(CharacterClass.Supernatural, 1)]
    [InlineData(CharacterClass.Supernatural, 2)]
    [InlineData(CharacterClass.Supernatural, 3)]
    [InlineData(CharacterClass.Supernatural, 4)]
    [InlineData(CharacterClass.Supernatural, 5)]
    [InlineData(CharacterClass.Supernatural, 6)]
    public void ReviewedGeneralTalentsFillAvatarBudgetsOnlyWithVerifiedAcquisition(CharacterClass characterClass, int level)
    {
        var state = ReviewedCampaign();
        var built = Build(Request(characterClass, level), state.Assets, characterClass == CharacterClass.Supernatural ? Relic() : null).Value!;
        var mastery = BuildMasteries(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var withoutPlan = CandidateTalentAuthority.Resolve(state, mastery, policies).Value!;
        Assert.DoesNotContain(withoutPlan.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveAvatar: Plan(built));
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
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void AuthorizedAvatarCapDoesNotInventMissingTalentCatalog(int level)
    {
        var state = ReviewedCampaign();
        var built = Build(Request(CharacterClass.Supernatural, level), state.Assets, Relic()).Value!;
        Assert.Equal(10, built.Attributes.Identity.Cap);
        var mastery = BuildMasteries(built);
        var context = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state), prospectiveAvatar: Plan(built));
        Assert.True(context.IsSuccess, context.Error);
        Assert.DoesNotContain(context.Value!.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStarterTalents.ChooseRecipe(mastery, context.Value!, CandidateAttributeGenerationTests.Seed(), 0).Error);
        Assert.Null(CandidateTalentGeneration.Build(mastery, new(), context.Value!).Build);
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void AvatarAuthoritySealsAcquisitionAndRelicChoiceAndRechecksCurrentAsset()
    {
        var state = ReviewedCampaign();
        var request = Request(CharacterClass.Supernatural, 6);
        var built = Build(request, state.Assets, Relic()).Value!;
        var mastery = BuildMasteries(built);
        var plan = Plan(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveAvatar: plan).Value!;
        var changedAcquisition = Build(request, state.Assets, Relic(), choice: Choice() with { Moment = "Outro momento" }).Value!;
        var changedRelic = Build(request, state.Assets, Relic() with { PersonalizedForm = "Outra forma" }).Value!;
        foreach (var altered in new[] { changedAcquisition, changedRelic })
        {
            var revised = BuildMasteries(altered);
            Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revised, new(), context).Error);
            Assert.Equal("candidate_talent_avatar_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveAvatar: Plan(altered)).Error);
            Assert.True(CandidateTalentAuthority.Resolve(state, revised, policies, prospectiveAvatar: Plan(altered)).IsSuccess);
        }
        Assert.Equal("candidate_talent_avatar_plan_unverified", CandidateTalentAuthority.Resolve(state, mastery, policies,
            prospectiveAvatar: plan with { ProspectiveAcquisition = plan.ProspectiveAcquisition with { CommandId = Guid.NewGuid() } }).Error);
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal("candidate_talent_avatar_plan_unverified", CandidateTalentAuthority.Resolve(changed, mastery, policies, prospectiveAvatar: plan).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), plan.RelicPlan!, Guid.NewGuid(), 0).Value!;
        Assert.Equal("candidate_talent_avatar_plan_unverified", CandidateTalentAuthority.Resolve(state with { Assets = occupied }, mastery, policies, prospectiveAvatar: plan).Error);
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void MartialAvatarAuthorityRequiresExactAcquisitionAndOptInAndRetainsRevocation()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(level: 6)).Value!;
        var mastery = BuildMasteries(built);
        var plan = Plan(built);
        var policies = ReviewedStarterTalents.Policies(state);
        var context = CandidateTalentAuthority.Resolve(state, mastery, policies, prospectiveAvatar: plan).Value!;
        var revised = BuildMasteries(Build(Request(level: 6), choice: Choice() with { Source = "Outra fonte" }).Value!);
        Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(revised, new(), context).Error);
        var disabled = policies.Select(p => p with { AllowProspectiveAvatar = false }).ToArray();
        var blocked = CandidateTalentAuthority.Resolve(state, mastery, disabled, prospectiveAvatar: plan).Value!;
        Assert.DoesNotContain(blocked.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        var after = CandidateTalentAuthority.Resolve(revoked, mastery, policies, prospectiveAvatar: plan).Value!;
        Assert.DoesNotContain(after.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge && e.Key.Id == "MT07");
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStarterTalents.ChooseRecipe(mastery, after, CandidateAttributeGenerationTests.Seed(), 0).Error);
    }

    private static CandidateBuildPreview MaterializationPreview(CampaignState state, InitialAvatarAttributes built)
    {
        var mastery = BuildMasteries(built);
        var seed = CandidateAttributeGenerationTests.Seed();
        var context = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state), prospectiveAvatar: Plan(built));
        Assert.True(context.IsSuccess, context.Error);
        var recipe = ReviewedStarterTalents.ChooseRecipe(mastery, context.Value!, seed, 0).Value!;
        var talents = CandidateTalentGeneration.Build(mastery, recipe, context.Value!).Build!;
        var foundation = CandidateFoundation.Bind(mastery, talents).Value!;
        var equipment = CandidateEquipmentGeneration.Build(foundation, new([]),
            new(state, "quick-0", "starter-no-equipment", [], [], 2), seed, "starter", 0).Value!;
        var assembled = CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            new(state, "quick-0", "starter-no-capabilities", [], []), seed, "starter", 0);
        Assert.True(assembled.IsSuccess, assembled.Error);
        return assembled.Value!;
    }

    [Theory]
    [InlineData(CharacterClass.Martial, 1)]
    [InlineData(CharacterClass.Martial, 2)]
    [InlineData(CharacterClass.Martial, 3)]
    [InlineData(CharacterClass.Martial, 4)]
    [InlineData(CharacterClass.Martial, 5)]
    [InlineData(CharacterClass.Martial, 6)]
    [InlineData(CharacterClass.Supernatural, 1)]
    [InlineData(CharacterClass.Supernatural, 2)]
    [InlineData(CharacterClass.Supernatural, 3)]
    [InlineData(CharacterClass.Supernatural, 4)]
    [InlineData(CharacterClass.Supernatural, 5)]
    [InlineData(CharacterClass.Supernatural, 6)]
    public void CanonicalAvatarUsesRealCommandAndPreservesFourBudgetsWithoutAssetWrites(CharacterClass characterClass, int level)
    {
        var state = ReviewedCampaign();
        var supernatural = characterClass == CharacterClass.Supernatural;
        var built = Build(Request(characterClass, level), state.Assets, supernatural ? Relic() : null).Value!;
        var plan = Plan(built);
        var preview = MaterializationPreview(state, built);
        var command = Guid.NewGuid();
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(preview, state, "quick-0").Error);
        var result = CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveAvatar: plan, avatarCommand: command);
        Assert.True(result.IsSuccess, result.Error);
        var sheet = result.Value!;
        Assert.Equal(new AvatarAcquisition(command, Choice().Moment, Choice().Source), sheet.AvatarAcquisition);
        Assert.NotEqual(built.ProspectiveAcquisition.CommandId, sheet.AvatarAcquisition!.CommandId);
        Assert.Equal(new ManagedTechniqueAccess(false, supernatural), sheet.ManagedAccess);
        Assert.Equal(characterClass, SheetRules.Class(sheet));
        Assert.Equal(supernatural ? 10 : 6, SheetRules.Cap(sheet));
        Assert.Equal(level, sheet.Level);
        Assert.Equal(built.Attributes.Identity.RealIdentity, sheet.RacialIdentity);
        Assert.Equal(built.Attributes.Identity.ApparentRace, sheet.Profile.ApparentRace);
        Assert.Equal(preview.Foundation.Spent, SheetRules.Spent(sheet));
        Assert.Equal(preview.Resources.HpMaximum, SheetRules.HpMaximum(sheet));
        Assert.Equal(preview.Resources.Energy, EnergyRules.Derive(sheet).Value);
        Assert.Equal(preview.Resources.CurrentHp, sheet.CurrentHp);
        Assert.Equal(preview.Resources.CurrentEnergy, sheet.CurrentEnergy);
        Assert.Equal("", sheet.Secrets.AvatarAspect);
        Assert.False(sheet.Secrets.Access?.Avatar == true);
        Assert.Null(sheet.History);
        Assert.Null(SheetRules.Project(sheet, false).Private);
        Assert.Equal(sheet.AvatarAcquisition, SheetRules.Project(sheet, true).Private!.AvatarAcquisition);
        Assert.Null(state.Assets!.Bonds);
        Assert.Null(state.Assets!.History);
        Assert.Single(state.Assets!.Souls!);
        Assert.Single(state.Assets!.Techniques!);
        Assert.Single(state.Assets!.Ownership!);
    }

    [Fact]
    public void CanonicalAvatarRejectsMissingRealCommandChangedDeclarationAndMixedAdapters()
    {
        var state = ReviewedCampaign();
        var built = Build(Request(CharacterClass.Supernatural, 6), state.Assets, Relic()).Value!;
        var plan = Plan(built);
        var preview = MaterializationPreview(state, built);
        var command = Guid.NewGuid();
        const string error = "generation_materialization_unsupported";
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveAvatar: plan).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", avatarCommand: command).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveAvatar: plan, avatarCommand: Guid.Empty).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveAvatar: plan, avatarCommand: PreviewId).Error);
        var altered = plan with { Choice = plan.Choice with { Moment = "Outro momento" } };
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveAvatar: altered, avatarCommand: command).Error);
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state, "quick-0", prospectiveRelic: plan.RelicPlan, prospectiveAvatar: plan, avatarCommand: command).Error);
        var changed = state with { Assets = state.Assets! with { Relics = [Assert.Single(state.Assets!.Relics!) with { Integrity = 19 }] } };
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, changed, "quick-0", prospectiveAvatar: plan, avatarCommand: command).Error);
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), plan.RelicPlan!, Guid.NewGuid(), 0).Value!;
        Assert.Equal(error, CandidateCanonicalSheet.Materialize(preview, state with { Assets = occupied }, "quick-0", prospectiveAvatar: plan, avatarCommand: command).Error);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture revoke", false).Value!;
        Assert.Equal("generation_materialization_talent_changed", CandidateCanonicalSheet.Materialize(preview, revoked, "quick-0", prospectiveAvatar: plan, avatarCommand: command).Error);
        Assert.Null(state.Assets!.Bonds);
    }

}
