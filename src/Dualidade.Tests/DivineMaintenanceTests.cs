using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class DivineMaintenanceTests
{
    private static EnergyPolicy Hartowanie => new("qa-hart-upkeep", "Hartowanie", "fixture", EnergyCategory.Conventional, 75,
        Maintenance: true, SurchargeApplies: false, Source: "Fixture", ManifestationId: "qa-hart");
    private static EnergyPolicy Trwanie => new("qa-trwanie-upkeep", "Trwanie", "fixture", EnergyCategory.Conventional, 400,
        Maintenance: true, SurchargeApplies: false, Source: "Fixture", ManifestationId: "qa-trwanie");

    private static SheetState Frozen(decimal energy, int control = 4)
    {
        var s = Character(TrwanieLifecycleTests.Ready(control: control), A);
        s = s with { CurrentEnergy = energy };
        return TrwanieTests.Hit(TrwanieTests.Begin(s), 200);
    }

    [Fact]
    public void BothAffordablePayTogetherAndDoNotCreateOverloadOrTouchFrozenHp()
    {
        var s = Frozen(475); var before = JsonSerializer.Serialize(s);
        var offer = DivineMaintenanceRules.Preview(s, Hartowanie, Trwanie, 20).Value!;
        Assert.True(offer.CanKeepBoth); Assert.False(offer.RequiresChoice);
        var result = DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20);
        Assert.True(result.IsSuccess, result.Error); var paid = result.Value!;
        Assert.True(paid.KeepHartowanie); Assert.True(paid.KeepTrwanie);
        Assert.Equal(75, paid.HartowaniePaid); Assert.Equal(400, paid.TrwaniePaid);
        Assert.Equal(0, paid.Sheet.CurrentEnergy); Assert.Equal(600, paid.Sheet.CurrentHp);
        Assert.Equal(s.Resources!.Health, paid.Sheet.Resources!.Health);
        Assert.Equal(s.Resources.ManifestationOverloads, paid.Sheet.Resources.ManifestationOverloads);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        Assert.Equal("divine_maintenance_choice_unavailable", DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20, DivineMaintenancePriority.Trwanie).Error);
    }

    [Theory]
    [InlineData(DivineMaintenancePriority.Hartowanie, 325, true, false)]
    [InlineData(DivineMaintenancePriority.Trwanie, 0, false, true)]
    public void InsufficientForBothDoesNotChooseOrDebitUntilExplicitPriority(DivineMaintenancePriority choice, int balance, bool hart, bool trwanie)
    {
        var s = Frozen(400); var before = JsonSerializer.Serialize(s);
        var offer = DivineMaintenanceRules.Preview(s, Hartowanie, Trwanie, 20).Value!;
        Assert.True(offer.RequiresChoice); Assert.True(offer.CanKeepHartowanie); Assert.True(offer.CanKeepTrwanie); Assert.False(offer.CanKeepBoth);
        Assert.Equal("divine_maintenance_choice_required", DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20).Error);
        var r = DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20, choice);
        Assert.True(r.IsSuccess, r.Error); Assert.Equal(balance, r.Value!.Sheet.CurrentEnergy);
        Assert.Equal(hart, r.Value.KeepHartowanie); Assert.Equal(trwanie, r.Value.KeepTrwanie);
        Assert.Equal(hart ? 75 : 0, r.Value.HartowaniePaid); Assert.Equal(trwanie ? 400 : 0, r.Value.TrwaniePaid);
        Assert.True(r.Value.Sheet.Resources!.Health!.Frozen); Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void OnlyOneAffordableStillRequiresConfirmationAndRejectsImpossibleChoice()
    {
        var s = Frozen(100);
        var o = DivineMaintenanceRules.Preview(s, Hartowanie, Trwanie, 20).Value!;
        Assert.True(o.RequiresChoice); Assert.True(o.CanKeepHartowanie); Assert.False(o.CanKeepTrwanie);
        Assert.Equal("divine_maintenance_choice_required", DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20).Error);
        Assert.Equal("divine_maintenance_choice_unavailable", DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20, DivineMaintenancePriority.Trwanie).Error);
        var r = DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20, DivineMaintenancePriority.Hartowanie);
        Assert.True(r.IsSuccess, r.Error); Assert.Equal(25, r.Value!.Sheet.CurrentEnergy);
    }

    [Fact]
    public void NeitherAffordableDoesNotChargeOrChoose()
    {
        var s = Frozen(74); var o = DivineMaintenanceRules.Preview(s, Hartowanie, Trwanie, 20).Value!;
        Assert.False(o.RequiresChoice); Assert.False(o.CanKeepBoth); Assert.False(o.CanKeepHartowanie); Assert.False(o.CanKeepTrwanie);
        var r = DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20);
        Assert.True(r.IsSuccess, r.Error); Assert.Same(s, r.Value!.Sheet);
        Assert.False(r.Value.KeepHartowanie); Assert.False(r.Value.KeepTrwanie);
        Assert.Equal(0, r.Value.HartowaniePaid + r.Value.TrwaniePaid);
    }

    [Fact]
    public void SumOfSimultaneousDemandMustFitLimitEvenWithEnoughBalance()
    {
        var s = Frozen(600);
        // Ajuste sintético: faixa válida do Limite de 1% a 100% da reserva.
        // Reduzir estoque só nesta fixture permite um limite entre os custos individuais e a soma.
        s = s with { Secrets = s.Secrets with { EnergyStock = 40000 }, Resources = s.Resources! with { LimitAdjustment = -1 } };
        // O mínimo pode variar com VON/CON; construir a faixa usando a reserva real.
        var reserve = EnergyRules.Derive(s).Value!.Reserve;
        Assert.True(reserve >= 600); Assert.True(reserve * .01m <= 450);
        s = s with { Resources = s.Resources! with { LimitAdjustment = 0 } };
        var derived = EnergyRules.Derive(s).Value!;
        s = s with { Resources = s.Resources! with { LimitAdjustment = (451 - derived.Limit) / reserve } };
        var actual = EnergyRules.Derive(s).Value!.Limit;
        Assert.InRange(actual, 400, 474);
        var o = DivineMaintenanceRules.Preview(s, Hartowanie, Trwanie, 20).Value!;
        Assert.True(o.RequiresChoice); Assert.True(o.CanKeepHartowanie); Assert.True(o.CanKeepTrwanie); Assert.False(o.CanKeepBoth);
        var r = DivineMaintenanceRules.Prepare(s, Hartowanie, Trwanie, 20, DivineMaintenancePriority.Trwanie);
        Assert.True(r.IsSuccess, r.Error); Assert.Equal(200, r.Value!.Sheet.CurrentEnergy); Assert.False(r.Value.KeepHartowanie);
    }

    [Fact]
    public void ContextAndSurchargeUseExistingCostsWithoutNewAccumulations()
    {
        var s = Frozen(1000, 2);
        var t = TrwanieCombatRules.ContextPolicy(s, new(Profile(A), CrimsonRounds: 1), Trwanie with { SurchargeApplies = true });
        s = s with { Resources = s.Resources! with { ManifestationOverloads = [new("qa-trwanie", 1, false)] } };
        var o = DivineMaintenanceRules.Preview(s, Hartowanie, t, 20).Value!;
        Assert.Equal(94, o.HartowanieCost); Assert.Equal(527, o.TrwanieCost);
        var r = DivineMaintenanceRules.Prepare(s, Hartowanie, t, 20);
        Assert.True(r.IsSuccess, r.Error); Assert.Equal(379, r.Value!.Sheet.CurrentEnergy);
        Assert.Equal(s.Resources!.ManifestationOverloads, r.Value.Sheet.Resources!.ManifestationOverloads);
    }

    [Fact]
    public void UnknownControlAndInvalidPairAreNotInterpretedAsInsufficientEnergy()
    {
        var s = Frozen(400);
        s = s with { Resources = s.Resources! with { ControlLevel = 0 } };
        Assert.False(DivineMaintenanceRules.Preview(s, Hartowanie, Trwanie, 20).IsSuccess);
        Assert.Equal("invalid_divine_maintenance_pair", DivineMaintenanceRules.Prepare(Frozen(400), Hartowanie, Hartowanie, 20).Error);
        Assert.Equal("invalid_divine_maintenance_pair", DivineMaintenanceRules.Prepare(Frozen(400), Hartowanie, Trwanie with { Maintenance = false }, 20).Error);
        Assert.Equal("invalid_divine_maintenance_pair", DivineMaintenanceRules.Prepare(Frozen(400), Hartowanie, Trwanie with { ManifestationId = Hartowanie.ManifestationId }, 20).Error);
    }
}
