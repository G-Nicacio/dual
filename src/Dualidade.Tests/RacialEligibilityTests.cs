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
}
