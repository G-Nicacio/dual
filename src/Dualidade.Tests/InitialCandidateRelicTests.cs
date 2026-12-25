using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialCandidateRelicTests
{
    private static SheetState Human() => SheetRules.Create() with { RacialIdentity = new(RacialOrigin.Human, null, null, "Fixture") };
    private static InitialCandidateRelic Choice() => new(0, "relic", "Forma", true, "Consentimento narrativo QA");
    private static AssetState Assets() => new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
        Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]);

    [Fact]
    public void ExistingRelicPlanPreservesOwnershipAndCreatesOnlyAnExclusiveBond()
    {
        var original = Assets();
        var sheet = Human();
        var choice = Choice();
        var plan = InitialCandidateRelicRules.Prepare(original, sheet, choice);
        Assert.True(plan.IsSuccess, plan.Error);
        var projected = InitialCandidateRelicRules.WithAccess(sheet);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(projected));
        Assert.Equal(6, SheetRules.Cap(projected));
        Assert.Equal(SheetRules.Spent(sheet), SheetRules.Spent(projected));
        Assert.Equal(SheetRules.HpMaximum(sheet), SheetRules.HpMaximum(projected));
        var id = Guid.NewGuid();
        var command = Guid.NewGuid();
        var result = InitialCandidateRelicRules.Register(original, id, plan.Value!, command, 13);
        Assert.True(result.IsSuccess, result.Error);
        var assets = result.Value!;
        var bond = Assert.Single(assets.Bonds!);
        Assert.Equal(id, bond.BearerId);
        Assert.Equal(13m, bond.Start);
        Assert.True(bond.Consent);
        Assert.False(bond.Release);
        Assert.Empty(bond.ManifestationIds);
        Assert.Null(bond.Revelations);
        Assert.Equal(original.Ownership, assets.Ownership);
        Assert.Equal(original.Relics, assets.Relics);
        Assert.Equal(original.Techniques, assets.Techniques);
        Assert.Equal(original.Souls, assets.Souls);
        Assert.Null(original.Bonds);
        Assert.Null(assets.Instances);
        Assert.True(AssetEngine.TechniqueAccess(assets, "tech", id));
        Assert.Equal(command, Assert.Single(assets.History!).CommandId);
        Assert.Equal("generation_relic_unavailable", InitialCandidateRelicRules.Register(assets, Guid.NewGuid(), plan.Value!, command, 14).Error);
    }

    [Theory]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Unawareness)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Unawareness)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Conflict)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Coexistence)]
    [InlineData(RacialEnergyNature.Demonic, HybridStage.Acceptance)]
    [InlineData(RacialEnergyNature.Divine, HybridStage.Assimilation)]
    public void HybridRelicPreservesNatureStageAndRacialAccess(RacialEnergyNature nature, HybridStage stage)
    {
        var sheet = Human() with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, nature, stage, "Fixture"),
            AcceptanceCapacities = stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null,
            AscensionUsage = stage is HybridStage.Unawareness or HybridStage.Assimilation ? null : new(0),
            ConventionalAscensionActive = stage is HybridStage.Unawareness or HybridStage.Assimilation ? null : false
        };
        var plan = InitialCandidateRelicRules.Prepare(Assets(), sheet, Choice());
        Assert.True(plan.IsSuccess, plan.Error);
        var projected = InitialCandidateRelicRules.WithAccess(sheet);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(projected));
        Assert.Equal(6, SheetRules.Cap(projected));
        Assert.Equal(sheet.RacialIdentity, projected.RacialIdentity);
        Assert.Equal(RacialAccessRules.Inspect(sheet), RacialAccessRules.Inspect(projected));
        Assert.Equal(AscensionBudgetRules.Describe(sheet), AscensionBudgetRules.Describe(projected));
        Assert.Equal(sheet.AcceptanceCapacities, projected.AcceptanceCapacities);
        Assert.Equal(SheetRules.Spent(sheet), SheetRules.Spent(projected));
        if (stage == HybridStage.Unawareness)
        {
            Assert.Equal(RacialForm.Unknown, RacialAccessRules.Inspect(projected).Form);
            Assert.Equal(RacialEligibility.Unknown, RacialAccessRules.Inspect(projected).Vox);
            Assert.Equal(AscensionBudgetKind.Manual, AscensionBudgetRules.Describe(projected).Kind);
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.InstinctiveResurgence(projected));
            Assert.Null(projected.VoxKnowledge);
            Assert.Null(projected.AscensionUsage);
            Assert.Null(projected.ConventionalAscensionActive);
        }
    }

    [Fact]
    public void RejectsInvalidConsentOriginAndUnverifiedOrChangedAssets()
    {
        var original = Assets();
        var sheet = Human();
        var choice = Choice();
        Assert.Equal("generation_relic_invalid_plan", InitialCandidateRelicRules.Prepare(original, sheet, choice with { Consent = false }).Error);
        Assert.Equal("generation_relic_invalid_plan", InitialCandidateRelicRules.Prepare(original, sheet, choice with { Source = "" }).Error);
        Assert.Equal("generation_relic_origin_unsupported", InitialCandidateRelicRules.Prepare(original, sheet with { Level = 5 }, choice).Error);
        Assert.Equal("generation_relic_origin_unsupported", InitialCandidateRelicRules.Prepare(original, sheet with { RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture") }, choice).Error);
        Assert.Equal("generation_relic_identity_unverified", InitialCandidateRelicRules.Prepare(original with { Ownership = [] }, sheet, choice).Error);
        Assert.Equal("generation_relic_identity_unverified", InitialCandidateRelicRules.Prepare(original with { Souls = [new("soul", "Alma", Guid.NewGuid())] }, sheet, choice).Error);
        var relic = Assert.Single(original.Relics!);
        Assert.Equal("generation_relic_unavailable", InitialCandidateRelicRules.Prepare(original with { Relics = [relic with { Integrity = 0 }] }, sheet, choice).Error);
        var plan = InitialCandidateRelicRules.Prepare(original, sheet, choice).Value!;
        Assert.Equal("generation_relic_plan_changed", InitialCandidateRelicRules.Register(original with { Relics = [relic with { Integrity = 19 }] }, Guid.NewGuid(), plan, Guid.NewGuid(), 0).Error);
        Assert.Null(original.Bonds);
    }
}
