using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class StrahlFixtureTests
{
    private static SheetState Sheet(decimal hp, decimal energy = 4000, bool eligible = true)
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: 100000), CurrentEnergy = energy, CurrentHp = hp };
        sheet = sheet with { Attributes = sheet.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? 320 : 10, NaturalBudgetCost = 0 }).ToArray() };
        return sheet with { Resources = new(ControlLevel: 2, LimitAdjustment: -.025m, VitalPaymentEligible: eligible, Health: HealthRules.Initialize(sheet)) };
    }

    private static Result<StrahlFixtureOutcome> Fire(SheetState caster, SheetState? target = null, int roll = 15, decimal range = 60,
        bool main = true, DamageTrait[]? traits = null, MitigationPolicy[]? mitigation = null, decimal defense = 11) =>
        StrahlFixtureRules.Resolve(caster, target ?? Sheet(1000), main, new(0), new(range), roll, defense, traits ?? [], mitigation ?? [], "fixture-shot", 0);

    [Theory]
    [InlineData(500, 50, LifeState.Alive)]
    [InlineData(400, 0, LifeState.Dead)]
    public void R001_ShotPrecedesVitalSettlement(int hp, int remaining, LifeState life)
    {
        var caster = Sheet(hp); var target = Sheet(1000);
        var beforeCaster = JsonSerializer.Serialize(caster); var beforeTarget = JsonSerializer.Serialize(target);
        Assert.Equal(1500, EnergyRules.Derive(caster).Value!.Limit);
        var result = Fire(caster, target); Assert.True(result.IsSuccess, result.Error); var shot = result.Value!;
        Assert.Equal(6250, shot.EnergyDemand); Assert.Equal(4000, shot.EnergyCost); Assert.Equal(450, shot.VitalCost);
        Assert.Equal(0, shot.Caster.CurrentEnergy); Assert.Equal((decimal)remaining, shot.Caster.CurrentHp);
        Assert.Equal(life, shot.Caster.Resources!.Health!.Life); Assert.Equal(0, shot.Caster.Resources.Health.DeathFailures);
        Assert.Equal(100000, shot.Caster.Secrets.EnergyStock); Assert.Equal(200, shot.Target.CurrentHp);
        Assert.Equal(HealthParcelKind.VitalCost, Assert.Single(shot.Caster.Resources.Health.Parcels!).Kind);
        Assert.Equal((decimal)Math.Min(hp, 450), Assert.Single(shot.Caster.Resources.Health.Parcels!).Applied);
        Assert.Collection(shot.Steps,
            step => { Assert.Equal(StrahlFixturePhase.EnergyCommitted, step.Phase); Assert.Equal((decimal)hp, step.CasterHp); Assert.Equal(1000, step.TargetHp); },
            step => { Assert.Equal(StrahlFixturePhase.ShotResolved, step.Phase); Assert.Equal((decimal)hp, step.CasterHp); Assert.Equal(LifeState.Alive, step.CasterLife); Assert.Equal(200, step.TargetHp); },
            step => { Assert.Equal(StrahlFixturePhase.VitalSettled, step.Phase); Assert.Equal((decimal)remaining, step.CasterHp); Assert.Equal(life, step.CasterLife); });
        Assert.False(shot.MainAvailable); Assert.False(shot.EchoEligible);
        Assert.Equal(beforeCaster, JsonSerializer.Serialize(caster)); Assert.Equal(beforeTarget, JsonSerializer.Serialize(target));
    }

    [Fact]
    public void MissStillSettlesCommittedSacrifice()
    {
        var shot = Fire(Sheet(400), roll: 1).Value!;
        Assert.False(shot.Hit); Assert.Null(shot.Damage); Assert.Equal(1000, shot.Target.CurrentHp);
        Assert.Equal(LifeState.Dead, shot.Caster.Resources!.Health!.Life); Assert.Equal(450, shot.VitalCost);
    }

    [Fact]
    public void R002_OrdinaryVoxCannotUseStrahlExceptionAndStandaloneStillRejectsLethal()
    {
        var sheet = Sheet(400);
        var vox = new EnergyPolicy("vox", "Fixture Vox", "test", EnergyCategory.Vox, 5000, Source: "fixture");
        Assert.Equal("energy_limit_exceeded", EnergyRules.Pay(sheet, [vox], false, 0).Error);
        var strahl = vox with { Category = EnergyCategory.Strahl, IgnoreLimit = true, VitalPayment = true };
        Assert.Equal("lethal_strahl_requires_joint_resolution", EnergyRules.Pay(sheet, [strahl], false, 0).Error);
    }

    [Fact]
    public void R003_CriticalUsesFixedDamageAndNeverEcho()
    {
        var shot = Fire(Sheet(1000, 7000), roll: 20, traits: [new(DamageType.Cursed, Resistant: true)]).Value!;
        Assert.True(shot.Critical); Assert.False(shot.EchoEligible); Assert.Equal(1200, shot.Damage!.Gross);
        Assert.Equal(600, shot.Damage.Final); Assert.Equal(400, shot.Target.CurrentHp);
        Assert.Equal(6250, shot.EnergyCost); Assert.Equal(750, shot.Caster.CurrentEnergy); Assert.Equal(0, shot.VitalCost);
    }

    [Fact]
    public void RejectsBeforeCommitForEqualityFrozenRangeActionOrIneligibleDeficit()
    {
        var caster = Sheet(450); var before = JsonSerializer.Serialize(caster);
        Assert.Equal("vital_payment_boundary_pending", Fire(caster).Error);
        var frozen = caster with { CurrentEnergy = 7000, Resources = caster.Resources! with { Health = caster.Resources!.Health! with { Frozen = true } } };
        Assert.Equal("strahl_blocked_while_frozen", Fire(frozen).Error);
        Assert.Equal("strahl_out_of_range", Fire(caster, range: 60.01m).Error);
        Assert.Equal("invalid_strahl_fixture", Fire(caster, main: false).Error);
        Assert.Equal("insufficient_energy", Fire(Sheet(500, eligible: false)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(caster));
    }

    [Fact]
    public void WillAndMasteryAffectAccuracyAndOverloadStaysPerManifestation()
    {
        var caster = Sheet(1000, 10000) with { Masteries = [new("strahl-fixture", 3, 0)] };
        var shot = Fire(caster, roll: 8, defense: 11).Value!;
        Assert.Equal(11, shot.AttackTotal); Assert.True(shot.Hit);
        var overload = Assert.Single(shot.Caster.Resources!.ManifestationOverloads!);
        Assert.Equal("strahl-fixture", overload.ManifestationId); Assert.Equal(1, overload.Accumulations);
        var again = Fire(shot.Caster with { CurrentEnergy = 10000 }, roll: 8, defense: 11).Value!;
        Assert.Equal(7813, again.EnergyCost); Assert.Equal(2, Assert.Single(again.Caster.Resources!.ManifestationOverloads!).Accumulations);
    }

    [Fact]
    public void TargetMitigationCannotReduceVitalCost()
    {
        var shot = Fire(Sheet(500), traits: [new(DamageType.Cursed, Immune: true)]).Value!;
        Assert.True(shot.Hit); Assert.Equal(0, shot.Damage!.Final); Assert.Equal(1000, shot.Target.CurrentHp);
        Assert.Equal(450, shot.VitalCost); Assert.Equal(50, shot.Caster.CurrentHp);
    }
}
