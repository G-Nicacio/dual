using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RacialEligibilityTests
{
    private static RacialIdentity Identity(RacialOrigin? origin, HybridStage? stage = null, RacialEnergyNature? nature = null) =>
        new(origin, nature, stage, "RESERVED_RACIAL_FIXTURE");

    [Fact]
    public void MortalOriginMeetsAvatarRequirementRegardlessOfHybridStage()
    {
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.Avatar(Identity(RacialOrigin.Human)));
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.Avatar(Identity(RacialOrigin.Hybrid)));
        foreach (var stage in Enum.GetValues<HybridStage>())
            Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.Avatar(Identity(RacialOrigin.Hybrid, stage)));
    }

    [Fact]
    public void PureOriginsAndProfaneDoNotMeetAvatarRequirement()
    {
        foreach (var origin in new[] { RacialOrigin.PureDemon, RacialOrigin.PureGoddess, RacialOrigin.Profane })
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.Avatar(Identity(origin)));
    }

    [Fact]
    public void LegacyLabelsAndUnknownOrInvalidOriginAreNotEvidence()
    {
        var sheet = SheetRules.Create() with
        {
            Secrets = new(RealRace: "Humano", Nature: "Divina", EnergyStock: 1000000, Access: new(Avatar: true))
        };
        RacialIdentity?[] unknown =
        [
            sheet.RacialIdentity,
            Identity(null, nature: RacialEnergyNature.Human),
            Identity((RacialOrigin)999),
            Identity(RacialOrigin.Human) with { Source = "" }
        ];
        foreach (var item in unknown)
        {
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.Avatar(item));
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.ConventionalVox(item));
        }
    }

    [Fact]
    public void AvatarEligibilityDoesNotAcquireConditionOrAlterCharacter()
    {
        var sheet = SheetRules.Create() with
        {
            RacialIdentity = Identity(RacialOrigin.Hybrid, HybridStage.Assimilation, RacialEnergyNature.Demonic),
            Secrets = new(EnergyStock: 10000),
            CurrentHp = 23,
            CurrentEnergy = 17
        };
        var before = System.Text.Json.JsonSerializer.Serialize(sheet);
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.Avatar(sheet.RacialIdentity));
        Assert.Equal(4, SheetRules.Cap(sheet));
        Assert.False(SheetRules.HasSupernaturalAccess(sheet));
        Assert.Null(sheet.Secrets.Access);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(sheet));
    }

    [Fact]
    public void ConventionalVoxChecksPureOriginsWithoutGrantingKnowledge()
    {
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.Human)));
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.PureGoddess)));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.PureDemon), false));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.Profane)));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.Human), true));
    }

    [Fact]
    public void ConventionalVoxRechecksHybridMaskWithoutChangingIdentityOrAssumingAssimilation()
    {
        foreach (var stage in new[] { HybridStage.Unawareness, HybridStage.Conflict, HybridStage.Coexistence, HybridStage.Acceptance })
        {
            var identity = Identity(RacialOrigin.Hybrid, stage, RacialEnergyNature.Demonic);
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.ConventionalVox(identity));
            Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(identity, false));
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.ConventionalVox(identity, true));
            Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(identity, false));
        }
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.Hybrid), false));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.Hybrid, HybridStage.Assimilation), false));
    }

    [Fact]
    public void DemonicAssimilationPreservesVoxCompatibilityWithoutGrantingKnowledge()
    {
        var identity = Identity(RacialOrigin.Hybrid, HybridStage.Assimilation, RacialEnergyNature.Demonic);
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(identity));
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(identity, false));
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(identity, true));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.ConventionalVox(Identity(RacialOrigin.PureDemon)));
    }

    [Fact]
    public void PureOriginsHaveOnlyTheirCorrespondingRacialWeakness()
    {
        var demon = Identity(RacialOrigin.PureDemon);
        var goddess = Identity(RacialOrigin.PureGoddess);
        var human = Identity(RacialOrigin.Human);
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.SolarWeakness(demon));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.CursedCorrosionWeakness(demon));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.SolarWeakness(goddess));
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.CursedCorrosionWeakness(goddess));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.SolarWeakness(human));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.CursedCorrosionWeakness(human));
    }

    [Fact]
    public void PartialHybridWeaknessRequiresEffectiveFormRatherThanRecordedNature()
    {
        foreach (var stage in new[] { HybridStage.Unawareness, HybridStage.Conflict, HybridStage.Coexistence, HybridStage.Acceptance })
        {
            var identity = Identity(RacialOrigin.Hybrid, stage, RacialEnergyNature.Demonic);
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.SolarWeakness(identity));
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.CursedCorrosionWeakness(identity));
            foreach (var nature in Enum.GetValues<RacialEnergyNature>())
            {
                Assert.Equal(nature == RacialEnergyNature.Demonic ? RacialEligibility.Eligible : RacialEligibility.Ineligible,
                    RacialEligibilityRules.SolarWeakness(identity, nature));
                Assert.Equal(nature == RacialEnergyNature.Divine ? RacialEligibility.Eligible : RacialEligibility.Ineligible,
                    RacialEligibilityRules.CursedCorrosionWeakness(identity, nature));
            }
        }
    }

    [Fact]
    public void AssimilationExcludesPartialFormWeaknessesWithoutGrantingResourcesOrHealing()
    {
        foreach (var nature in Enum.GetValues<RacialEnergyNature>())
        {
            var sheet = SheetRules.Create() with
            {
                RacialIdentity = Identity(RacialOrigin.Hybrid, HybridStage.Assimilation, nature),
                CurrentHp = 23,
                CurrentEnergy = 17
            };
            var before = System.Text.Json.JsonSerializer.Serialize(sheet);
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.SolarWeakness(sheet.RacialIdentity));
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.CursedCorrosionWeakness(sheet.RacialIdentity));
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.SolarWeakness(sheet.RacialIdentity, nature));
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.CursedCorrosionWeakness(sheet.RacialIdentity, nature));
            Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(sheet));
        }
    }

    [Fact]
    public void MissingInvalidAndExceptionalEvidenceDoesNotDecideRacialWeakness()
    {
        RacialIdentity?[] unknown = [null, Identity(RacialOrigin.Profane), Identity(RacialOrigin.Hybrid), Identity((RacialOrigin)999)];
        foreach (var identity in unknown)
        {
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.SolarWeakness(identity, RacialEnergyNature.Demonic));
            Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.CursedCorrosionWeakness(identity, RacialEnergyNature.Divine));
        }
        var partial = Identity(RacialOrigin.Hybrid, HybridStage.Conflict);
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.SolarWeakness(partial, (RacialEnergyNature)999));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.CursedCorrosionWeakness(partial, (RacialEnergyNature)999));
    }

    private static SheetState ResurgenceCandidate(HybridStage? stage, LifeState life) => SheetRules.Create() with
    {
        RacialIdentity = Identity(RacialOrigin.Hybrid, stage, RacialEnergyNature.Demonic),
        CurrentHp = life == LifeState.Alive ? 1 : 0,
        CurrentEnergy = 0,
        Resources = new(Health: new(Life: life))
    };

    [Fact]
    public void ResurgenceRequiresTrueDeathBetweenConflictAndAcceptance()
    {
        foreach (var stage in Enum.GetValues<HybridStage>())
        {
            var expected = stage is HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance
                ? RacialEligibility.Eligible : RacialEligibility.Ineligible;
            Assert.Equal(expected, RacialEligibilityRules.InstinctiveResurgence(ResurgenceCandidate(stage, LifeState.Dead)));
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.InstinctiveResurgence(ResurgenceCandidate(stage, LifeState.Dying)));
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.InstinctiveResurgence(ResurgenceCandidate(stage, LifeState.Alive)));
        }
    }

    [Fact]
    public void ResurgenceNeverInfersDeathFromZeroHpOrMissingEvidence()
    {
        var sheet = ResurgenceCandidate(HybridStage.Conflict, LifeState.Dead);
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(sheet with { Resources = null }));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(sheet with { RacialIdentity = null }));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(ResurgenceCandidate(null, LifeState.Dead)));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(ResurgenceCandidate(HybridStage.Conflict, LifeState.Unrecorded)));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(sheet with { CurrentHp = 1 }));
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(sheet with { Resources = new(Health: new(LifeState.Dead, Frozen: true)) }));
        foreach (var origin in new[] { RacialOrigin.Human, RacialOrigin.PureDemon, RacialOrigin.PureGoddess, RacialOrigin.Profane })
            Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.InstinctiveResurgence(sheet with { RacialIdentity = Identity(origin) }));
    }

    [Fact]
    public void ResurgenceEligibilityDoesNotReviveOrRestoreResources()
    {
        var sheet = ResurgenceCandidate(HybridStage.Acceptance, LifeState.Dead) with { AscensionUsage = new(10) };
        var before = System.Text.Json.JsonSerializer.Serialize(sheet);
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.InstinctiveResurgence(sheet));
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(sheet));
        Assert.Equal(0m, sheet.CurrentHp);
        Assert.Equal(0m, sheet.CurrentEnergy);
        Assert.Equal(LifeState.Dead, sheet.Resources!.Health!.Life);
        Assert.Equal(10, sheet.AscensionUsage!.SpentRounds);
    }
}
