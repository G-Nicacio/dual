using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class HartowanieFixtureTests
{
    private static SheetState Sheet(decimal balance = 1000, decimal stock = 100000)
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: stock), CurrentEnergy = balance, CurrentHp = 70 };
        return sheet with { Resources = new(ControlLevel: 2, Health: HealthRules.Initialize(sheet)) };
    }

    private static DamageResolution Damage(int rank, decimal maximum, DamageComponent[] components, MitigationPolicy[]? other = null)
    {
        var profile = HartowanieFixtureRules.Prepare(rank).Value!;
        var result = CombatMath.Damage(components, [], [.. (other ?? []), profile.Protection], maximum);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Theory]
    [InlineData(0, 850, 100)]
    [InlineData(1, 800, 100)]
    [InlineData(2, 750, 100)]
    [InlineData(3, 700, 100)]
    [InlineData(4, 650, 75)]
    [InlineData(5, 600, 75)]
    public void R015_AllRanksHaveIndependentReductionAndMaintenanceReference(int rank, int expected, int upkeep)
    {
        var profile = HartowanieFixtureRules.Prepare(rank).Value!;
        Assert.Equal((decimal)upkeep, profile.MaintenanceReference);
        Assert.Equal((decimal)expected, Damage(rank, 1000, [new(DamageType.Physical, 1000)]).Final);
        Assert.False(profile.Activation.EcoEligible);
        Assert.False(profile.Activation.IgnoreLimit);
        Assert.False(profile.Activation.VitalPayment);
    }

    [Theory]
    [InlineData(400, 5000, 0)]
    [InlineData(500, 5000, 300)]
    [InlineData(500, 6000, 300)]
    public void R016_R018_MasterThresholdIsStrict(int raw, int hp, int expected)
    {
        Assert.Equal((decimal)expected, Damage(5, hp, [new(DamageType.Physical, raw)]).Final);
    }

    [Fact]
    public void R019_R020_MixedImpactIsNotTwoSeparateImpacts()
    {
        DamageComponent a = new(DamageType.Physical, 250), b = new(DamageType.Cursed, 250);
        Assert.Equal(300m, Damage(5, 5000, [a, b]).Final);
        Assert.Equal(0m, Damage(5, 5000, [a]).Final);
        Assert.Equal(0m, Damage(5, 5000, [b]).Final);
    }

    [Fact]
    public void R021_R027_ZeroCursedImpactHasNoHpLossOrDamageParcel()
    {
        var sheet = Sheet();
        sheet = sheet with
        {
            CurrentHp = 1000,
            Attributes = sheet.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? 320 : 10, NaturalBudgetCost = 0 }).ToArray()
        };
        sheet = sheet with { Resources = sheet.Resources! with { Health = HealthRules.Initialize(sheet) } };
        Assert.Equal(1000m, SheetRules.HpMaximum(sheet));
        var damage = Damage(5, SheetRules.HpMaximum(sheet), [new(DamageType.Cursed, 80)]);
        var impact = CombatImpactRules.ApplyResolved(sheet, damage, "hart-fixture-impact", 0).Value!;
        Assert.Equal(80m, damage.Prevented);
        Assert.Equal(0m, impact.Applied);
        Assert.Equal(sheet.CurrentHp, impact.Sheet.CurrentHp);
        Assert.Empty(impact.Sheet.Resources!.Health!.Parcels!);
    }

    [Fact]
    public void R022_ResidualIsExcludedEvenInsideMixedImpact()
    {
        var damage = Damage(5, 5000, [new(DamageType.Physical, 250), new(DamageType.Cursed, 100, Direct: false)]);
        Assert.Equal(100m, damage.Final);
        Assert.Equal(0m, damage.Components[0].Amount);
        Assert.Equal(100m, damage.Components[1].Amount);
    }

    [Fact]
    public void R023_ExpertMaintenanceReferenceBeforeControl()
    {
        Assert.Equal(94m, HartowanieFixtureRules.MaintenanceCostWithoutModifiers(4, 2).Value);
        Assert.Equal(125m, HartowanieFixtureRules.MaintenanceCostWithoutModifiers(3, 2).Value);
        Assert.False(HartowanieFixtureRules.MaintenanceCostWithoutModifiers(4, 0).IsSuccess);
    }

    [Fact]
    public void R026_MitigationMultipliesAndOtherDefenseIsNotAttributedToHartowanie()
    {
        MitigationPolicy armor = new("armor", "fixture", .25m);
        var result = Damage(5, 5000, [new(DamageType.Physical, 1000)], [armor]);
        Assert.Equal(450m, result.Final);
        // Prevented is the existing aggregate for all defenses, not racial credit.
        Assert.Equal(550m, result.Prevented);
    }

    [Fact]
    public void ActivationRequiresSuccessfulPersonalPaymentAndConsumesBonusInCandidate()
    {
        var sheet = Sheet();
        var before = JsonSerializer.Serialize(sheet);
        var result = HartowanieFixtureRules.Activate(sheet, 5, true, 0);
        Assert.True(result.IsSuccess, result.Error);
        var active = result.Value!;
        Assert.Equal(250m, active.Payment.OwnCost);
        Assert.Equal(750m, active.Payment.Sheet.CurrentEnergy);
        Assert.Equal(0m, active.Payment.VitalCost);
        Assert.False(active.BonusAvailable);
        Assert.Equal(1, Assert.Single(active.Payment.Sheet.Resources!.ManifestationOverloads!).Accumulations);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        Assert.Null(HartowanieFixtureRules.Activate(sheet, 5, false, 0).Value);
        Assert.Equal("insufficient_energy", HartowanieFixtureRules.Activate(Sheet(200), 5, true, 0).Error);
        Assert.Equal("energy_limit_exceeded", HartowanieFixtureRules.Activate(Sheet(500, 10000), 5, true, 0).Error);
        Assert.False(HartowanieFixtureRules.Prepare(6).IsSuccess);
    }
}
