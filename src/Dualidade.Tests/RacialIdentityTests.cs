using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RacialIdentityTests
{
    private static readonly RacialIdentity Identity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic,
        HybridStage.Conflict, "RESERVED_RACIAL_FIXTURE");

    [Fact]
    public void LegacyLabelsAreNotEvidenceAndNullMetadataDoesNotChangeJson()
    {
        var sheet = SheetRules.Create() with
        {
            Profile = new(ApparentRace: "Humano"),
            Secrets = new(RealRace: "Híbrido", Nature: "Demoníaca")
        };
        var json = JsonSerializer.Serialize(sheet);
        Assert.DoesNotContain("RacialIdentity", json);
        var restored = JsonSerializer.Deserialize<SheetState>(json)!;
        Assert.Null(restored.RacialIdentity);
        Assert.Equal(json, JsonSerializer.Serialize(restored));
        Assert.DoesNotContain("RacialIdentity", JsonSerializer.Serialize(SheetRules.Project(restored, true)));
    }

    [Fact]
    public void TypedIdentitySurvivesSerializationAndRemainsPrivate()
    {
        var original = SheetRules.Create() with { Profile = new(ApparentRace: "Humano") };
        var sheet = original with { RacialIdentity = Identity };
        Assert.True(SheetRules.Validate(sheet).IsSuccess);
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.Equal(Identity, restored.RacialIdentity);
        Assert.Equal(Identity, SheetRules.Project(restored, true).Private!.RacialIdentity);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)),
            JsonSerializer.Serialize(SheetRules.Project(restored, false)));
    }

    [Fact]
    public void IdentityDoesNotGrantClassAvatarOrResources()
    {
        var original = SheetRules.Create() with { CurrentHp = 23, CurrentEnergy = 17, Secrets = new(EnergyStock: 10000) };
        var sheet = original with { RacialIdentity = Identity };
        Assert.Equal(SheetRules.Class(original), SheetRules.Class(sheet));
        Assert.Equal(SheetRules.Cap(original), SheetRules.Cap(sheet));
        Assert.False(SheetRules.HasSupernaturalAccess(sheet));
        Assert.Equal(original, sheet with { RacialIdentity = null });
        Assert.Equal(SheetRules.HpMaximum(original), SheetRules.HpMaximum(sheet));
    }

    [Fact]
    public void ProfileAndLegacyConfigurationDoNotRewriteConfirmedIdentity()
    {
        var sheet = SheetRules.Create() with { RacialIdentity = Identity };
        var changed = SheetRules.Change(sheet, new(SheetAction.EditProfile, Profile: new(ApparentRace: "Humano")), true, [], null);
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.Equal(Identity, changed.Value!.RacialIdentity);
        var configured = SheetRules.Change(changed.Value!, new(SheetAction.Configure,
            Secrets: new(RealRace: "Rótulo antigo", Nature: "Não classificada"), Reason: "Fixture"), true, [], null);
        Assert.True(configured.IsSuccess, configured.Error);
        Assert.Equal(Identity, configured.Value!.RacialIdentity);
        Assert.Equal("Humano", configured.Value!.Profile.ApparentRace);
    }

    [Fact]
    public void InvalidTypedIdentityIsRejectedAndUnknownRemainsRepresentable()
    {
        Assert.True(RacialIdentityRules.Validate(null).IsSuccess);
        Assert.True(RacialIdentityRules.Validate(new(RacialOrigin.Hybrid, null, null, "fixture")).IsSuccess);
        RacialIdentity[] invalid =
        [
            Identity with { Source = " " },
            Identity with { Origin = (RacialOrigin)999 },
            Identity with { Nature = (RacialEnergyNature)999 },
            Identity with { Stage = (HybridStage)999 },
            Identity with { Origin = RacialOrigin.Human },
            Identity with { Origin = null },
            new(null, null, null, "fixture")
        ];
        foreach (var item in invalid)
            Assert.Equal("invalid_racial_identity", SheetRules.Validate(SheetRules.Create() with { RacialIdentity = item }).Error);
    }
}
