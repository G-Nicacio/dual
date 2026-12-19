using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class CorrosionTests
{
    public static SheetState Goddess(decimal hp = 1000) => SolarExposureTests.Sheet(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, hp: hp);
    public static SheetState Hit(SheetState sheet, decimal amount, string id = "impact", decimal reduction = 0, bool direct = true)
    {
        var resolved = CombatMath.Damage([new(DamageType.Cursed, amount, Direct: direct)], [], reduction == 0 ? [] : [new("fixture", "Fixture", reduction)], SheetRules.HpMaximum(sheet)).Value!;
        var r = CombatImpactRules.ApplyResolved(sheet, resolved, id, 0, sources: [new(CharacterId: CombatEngineTests.B, DefinitionId: "fixture-spell", DefinitionVersion: "test-1", Nature: DamageSourceNature.Demonic)]);
        Assert.True(r.IsSuccess, r.Error); return r.Value!.Sheet;
    }
    public static SheetState Tick(SheetState s, decimal at) { var r = CorrosionRules.Tick(s, at); Assert.True(r.IsSuccess, r.Error); return r.Value!; }

    [Theory]
    [InlineData(false, 15)]
    [InlineData(true, 7)]
    public void FloorEachTickWithoutFractionalCarry(bool hybrid, decimal perTick)
    {
        var s = hybrid ? SolarExposureTests.Sheet(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Coexistence, true) : Goddess();
        s = Hit(s, 100); var i = Assert.Single(s.Resources!.RacialEffects!.Corrosions!); Assert.Equal(perTick, i.TickDamage);
        Assert.Equal(100, i.Base); Assert.Equal(CombatEngineTests.B, i.Components[0].Source!.CharacterId);
        for (var t = 10; t <= 30; t += 10) s = Tick(s, t);
        Assert.Equal(900 - perTick * 3, s.CurrentHp); Assert.Single(s.Resources!.RacialEffects!.Corrosions!);
        Assert.Equal(0, s.Resources!.RacialEffects!.Corrosions![0].Remaining);
        Assert.Equal(900 - perTick * 3, Tick(s, 40).CurrentHp);
    }

    [Fact]
    public void PostMitigationPreClampBaseRemains600WhenOnly100HpExists()
    {
        var s = Hit(Goddess(100), 1000, reduction: .4m); Assert.Equal(0, s.CurrentHp);
        var i = Assert.Single(s.Resources!.RacialEffects!.Corrosions!); Assert.Equal(600, i.Base); Assert.Equal(90, i.TickDamage);
        var failures = s.Resources.Health!.DeathFailures;
        s = Tick(s, 10); Assert.Equal(failures, s.Resources!.Health!.DeathFailures); Assert.Equal(2, s.Resources!.RacialEffects!.Corrosions![0].Remaining);
        var healed = HealthRules.Apply(s, new(HealthAction.Heal, 100, ParcelIds: ["impact:0"]), "heal", 11); Assert.True(healed.IsSuccess, healed.Error);
        s = Tick(healed.Value!, 20); Assert.Equal(10, s.CurrentHp); Assert.Equal(1, s.Resources!.RacialEffects!.Corrosions![0].Remaining);
        Assert.Single(s.Resources.RacialEffects.Corrosions); // Não existe corrosão de corrosão.
    }

    [Fact]
    public void AnnihilationResidualAndOtherRacesNeverCreateCorrosion()
    {
        Assert.Empty(Hit(Goddess(), 100, reduction: 1).Resources!.RacialEffects!.Corrosions ?? []);
        Assert.Empty(Hit(Goddess(), 100, direct: false).Resources!.RacialEffects!.Corrosions ?? []);
        foreach (var s in new[] { SolarExposureTests.Sheet(), SolarExposureTests.Sheet(RacialOrigin.Human, RacialEnergyNature.Human),
            SolarExposureTests.Sheet(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Coexistence, false),
            SolarExposureTests.Sheet(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Assimilation) })
            Assert.Empty(Hit(s, 100).Resources!.RacialEffects!.Corrosions ?? []);
        var unknown = Goddess() with { RacialIdentity = null }; unknown = Hit(unknown, 100);
        Assert.Single(unknown.Resources!.RacialEffects!.Pending!); Assert.Empty(unknown.Resources.RacialEffects.Corrosions ?? []);
    }

    [Fact]
    public void IndependentInstancesAndTrwanieKeepOriginalAndResidualSeparate()
    {
        var s = TrwanieTests.Begin(Goddess(600)); s = Hit(s, 100, "one"); s = Hit(s, 200, "two");
        s = Tick(s, 10); Assert.Equal(600, s.CurrentHp); Assert.Equal(4, s.Resources!.Health!.Trwanie!.Impacts.Length);
        Assert.Equal(345, s.Resources.Health.Trwanie.Impacts.Sum(i => i.Components.Sum(c => c.Amount)));
        var snapshot = JsonSerializer.Serialize(s); Assert.Equal(snapshot, JsonSerializer.Serialize(Tick(s, 10)));
        s = TrwanieTests.End(s); Assert.Equal(255, s.CurrentHp); Assert.Equal(2, s.Resources!.RacialEffects!.Corrosions!.Length);
        Assert.All(s.Resources.RacialEffects.Corrosions, i => Assert.Equal(2, i.Remaining));
    }

    [Fact]
    public void SimultaneousResidualsThatCouldDownDoNotPickSourcePriority()
    {
        var s = Hit(Hit(Goddess(), 100, "one"), 100, "two");
        s = s with { CurrentHp = 20 }; var before = JsonSerializer.Serialize(s);
        Assert.Equal("corrosion_simultaneous_requires_arbitration", CorrosionRules.Tick(s, 10).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void AscensionExitPurgesAndReentryDoesNotRestartUntilOriginalEnd()
    {
        var s = Hit(SolarExposureTests.Sheet(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Coexistence, true), 100);
        var ended = AscensionBudgetRules.EndConventionalAscension(s); Assert.True(ended.IsSuccess, ended.Error);
        s = CorrosionRules.Reconcile(s, ended.Value!); Assert.True(Assert.Single(s.Resources!.RacialEffects!.Corrosions!).Purged);
        Assert.Equal(30, s.Resources.RacialEffects.CorrosionBlockedUntil);
        s = s with { ConventionalAscensionActive = true };
        s = Hit(s, 100, "blocked"); Assert.Single(s.Resources!.RacialEffects!.Corrosions!);
        var d = CombatMath.Damage([new(DamageType.Cursed, 100)], [], [], 1000).Value!;
        var r = CombatImpactRules.ApplyResolved(s, d, "after-window", 30); Assert.True(r.IsSuccess, r.Error);
        Assert.Equal(2, r.Value!.Sheet.Resources!.RacialEffects!.Corrosions!.Length);
    }
}
