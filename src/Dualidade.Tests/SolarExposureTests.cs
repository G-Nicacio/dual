using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class SolarExposureTests
{
    public static SheetState Sheet(RacialOrigin origin = RacialOrigin.PureDemon, RacialEnergyNature nature = RacialEnergyNature.Demonic,
        HybridStage? stage = null, bool? active = null, decimal energy = 300, decimal hp = 1000, SolarIncidence incidence = SolarIncidence.Direct)
    {
        var s = CombatEngineTests.Sheet(320) with
        {
            CurrentHp = hp,
            CurrentEnergy = energy,
            RacialIdentity = new(origin, nature, stage, "Fixture racial explícita"),
            AscensionUsage = stage is null or HybridStage.Assimilation ? null : new(0),
            ConventionalAscensionActive = active
        };
        return s with { Resources = s.Resources! with { Health = HealthRules.Initialize(s), RacialEffects = new(new(incidence, "Sol sintético")) } };
    }
    public static SheetState Tick(SheetState s, decimal at = 10) { var r = SolarExposureRules.Tick(s, at); Assert.True(r.IsSuccess, r.Error); return r.Value!; }

    [Theory]
    [InlineData(SolarIncidence.Direct, 1500, 500, 1000)]
    [InlineData(SolarIncidence.Clouded, 1500, 1000, 1000)]
    [InlineData(SolarIncidence.None, 1500, 1500, 1000)]
    [InlineData(SolarIncidence.Direct, 300, 0, 1000)]
    [InlineData(SolarIncidence.Direct, 0, 0, 800)]
    [InlineData(SolarIncidence.Clouded, 0, 0, 900)]
    public void PureDrainAndZeroStartedTickNeverSpillIntoHp(SolarIncidence incidence, decimal before, decimal energy, decimal hp)
    {
        var s = Sheet(energy: before, incidence: incidence); var stock = s.Secrets.EnergyStock; var derived = EnergyRules.Derive(s).Value!;
        s = Tick(s); Assert.Equal(energy, s.CurrentEnergy); Assert.Equal(hp, s.CurrentHp);
        Assert.Equal(stock, s.Secrets.EnergyStock); Assert.Equal(derived, EnergyRules.Derive(s).Value!);
        Assert.Empty(s.Resources!.ManifestationOverloads ?? []);
        var snapshot = JsonSerializer.Serialize(s); Assert.Equal(snapshot, JsonSerializer.Serialize(Tick(s)));
        if (hp < 1000) Assert.True((Assert.Single(s.Resources.Health!.Parcels!).Restrictions & HealingRestriction.NoRegeneration) != 0);
    }

    [Theory]
    [InlineData(HybridStage.Coexistence, true, true)]
    [InlineData(HybridStage.Coexistence, false, false)]
    [InlineData(HybridStage.Assimilation, null, false)]
    public void HybridUsesAuthoritativeFormNotAppearance(HybridStage stage, bool? active, bool vulnerable)
    {
        var s = Sheet(RacialOrigin.Hybrid, stage: stage, active: active, energy: 1000);
        s = s with { Profile = s.Profile with { ApparentRace = "Demônio" } }; s = Tick(s);
        Assert.Equal(vulnerable ? 500 : 1000, s.CurrentEnergy);
        var zero = Tick(Sheet(RacialOrigin.Hybrid, stage: stage, active: active, energy: 0)); Assert.Equal(vulnerable ? 900 : 1000, zero.CurrentHp);
    }

    [Fact]
    public void MoribundIsHitAndTrwanieDefersSolarWithoutRegenerationCredit()
    {
        var dying = Sheet(energy: 0, hp: 0); dying = Tick(dying);
        Assert.Equal(1, dying.Resources!.Health!.DeathFailures); Assert.Equal(0, dying.CurrentHp);
        var frozen = TrwanieTests.Begin(Sheet(energy: 0, hp: 600)); frozen = Tick(frozen);
        Assert.Equal(600, frozen.CurrentHp); Assert.Single(frozen.Resources!.Health!.Trwanie!.Impacts);
        frozen = TrwanieTests.End(frozen); Assert.Equal(400, frozen.CurrentHp);
        Assert.True((Assert.Single(frozen.Resources!.Health!.Parcels!).Restrictions & HealingRestriction.NoRegeneration) != 0);
    }

    [Fact]
    public void UnrecordedHpDoesNotSuppressKnownEnergyDrainOrInventHp()
    {
        var s = Sheet() with { CurrentHp = null };
        s = s with { Resources = s.Resources! with { Health = HealthRules.Initialize(s) } };
        s = Tick(s); Assert.Equal(0, s.CurrentEnergy); Assert.Null(s.CurrentHp);
        Assert.Equal("health_not_recorded", SolarExposureRules.Tick(s, 20).Error);
    }

    [Fact]
    public void UnknownAndExceptionalIdentityAreNotInterpretedAsWeaknessOrImmunity()
    {
        var s = Sheet() with { RacialIdentity = null };
        Assert.Equal("solar_exposure_requires_arbitration", SolarExposureRules.Tick(s, 10).Error);
        Assert.Equal("invalid_solar_exposure", SolarExposureRules.Tick(Sheet(incidence: (SolarIncidence)20), 10).Error);
        Assert.Equal(300, Tick(Sheet(RacialOrigin.Human, RacialEnergyNature.Human)).CurrentEnergy);
        Assert.Equal(300, Tick(Sheet(RacialOrigin.PureGoddess, RacialEnergyNature.Divine)).CurrentEnergy);
    }
}
