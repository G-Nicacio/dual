using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class R16ControlTests
{
    private static EnergyPolicy Policy(decimal reference = 1000) => new("own", "Sintética", "1", EnergyCategory.Conventional, reference,
        true, SurchargeApplies: false, EcoEligible: true, Source: "fixture");
    [Theory]
    [InlineData(1, 2000)]
    [InlineData(2, 1250)]
    [InlineData(3, 1053)]
    [InlineData(4, 1000)]
    public void PermanentCategoriesHaveTheApprovedCosts(int level, int expected)
    {
        var sheet = Sheet(level: 4); sheet = sheet with { CurrentEnergy = 5000, Resources = sheet.Resources! with { ControlOverride = null, ControlLevel = level } };
        Assert.Equal(expected, EnergyRules.KnownCost(sheet, Policy()));
        var paid = EnergyRules.Pay(sheet, [Policy()], false, 0); Assert.True(paid.IsSuccess, paid.Error);
        Assert.Equal(5000 - expected, paid.Value!.Sheet.CurrentEnergy);
    }
    [Theory]
    [InlineData(.5, 1)]
    [InlineData(.8, 2)]
    [InlineData(.95, 3)]
    [InlineData(1, 4)]
    public void ExactLegacyValuesAreInterpretedWithoutRewritingEvidence(double value, int level)
    {
        var sheet = Sheet(); sheet = sheet with { Resources = sheet.Resources! with { ControlOverride = (decimal)value } };
        var raw = JsonSerializer.Serialize(sheet); Assert.Equal(level, EnergyRules.ControlLevel(sheet));
        _ = EnergyRules.Project(sheet, true); Assert.Equal(raw, JsonSerializer.Serialize(sheet));
        Assert.Equal(level == 0 ? 0 : Math.Min(4, level + 1), EnergyRules.ControlLevel(EnergyRules.FirstEchoControl(sheet)));
    }
    [Fact]
    public void AmbiguousLegacyBlocksOnlyItsPaymentAndIsNotRoundedByCrimsonOrConfiguration()
    {
        var sheet = Sheet(); sheet = sheet with { Resources = sheet.Resources! with { ControlOverride = .73m, Policies = [Policy(1)] } };
        Assert.True(EnergyRules.Validate(sheet).IsSuccess); Assert.Null(EnergyRules.KnownCost(sheet, Policy()));
        Assert.Equal("control_resolution_required", EnergyRules.Pay(sheet, [Policy(1)], false, 0).Error);
        Assert.Equal("control_resolution_required", CombatValidation.Payment(sheet, ["own"], true).Error);
        Assert.Equal(.73m, EnergyRules.FirstEchoControl(sheet).Resources!.ControlOverride);
        Assert.True(EnergyRules.Project(sheet, false).ControlResolutionRequired);
        var state = Setup(); state = state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() };
        var changed = ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.Configure, Configuration: new(ControlLevel: 3, Policies: [Policy(1)]), Reason: "Decisão sintética explícita"));
        Assert.True(changed.IsSuccess, changed.Error); var resolved = Character(changed.Value!, A);
        Assert.Equal(.73m, resolved.Resources!.ControlOverride); Assert.Equal(3, EnergyRules.ControlLevel(resolved));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ActualFirstEchoAdvancesOnceAndRefundsOnlyThisBlow(int category)
    {
        var a = Sheet(level: 4); a = a with { Resources = a.Resources! with { ControlLevel = category, Policies = [category == 0 ? Policy(25) with { ControlOverride = 1 } : Policy(25)] } };
        var s = Setup(a, Sheet(1000), Profile(A, Attack(damage: 1) with { EchoEligible = true, EnergyPolicyIds = ["own"] }));
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, AuthorizeFirstEcho: true, PhysicalRolls: [new(20, 20)]));
        var after = Character(s, A); Assert.True(Encounter(s).Events!.Single(e => e.Kind == "attack").Echo);
        Assert.Equal(category == 0 ? 0 : Math.Min(4, category + 1), EnergyRules.ControlLevel(after)); Assert.Equal(975, after.CurrentEnergy);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 20), new(4, 4)]));
        Assert.Equal(EnergyRules.ControlLevel(after), EnergyRules.ControlLevel(Character(s, A)));
        Assert.Equal(950, Character(s, A).CurrentEnergy);
    }
    [Fact]
    public void SpecialZeroCannotPayOrdinaryCostsOrBePromotedButApprovedExceptionalCostCanPay()
    {
        var a = Sheet(); a = a with { Resources = a.Resources! with { ControlLevel = 0 } };
        Assert.Equal("control_resolution_required", EnergyRules.Pay(a, [Policy(1)], false, 0).Error);
        Assert.Equal(0, EnergyRules.ControlLevel(EnergyRules.FirstEchoControl(a)));
        Assert.True(EnergyRules.Pay(a, [Policy(1) with { ControlOverride = 1 }], false, 0).IsSuccess);
    }
    [Fact]
    public void LegacyZeroPercentDoesNotProveTheSpecialCategory()
    {
        var a = Sheet(); a = a with { Resources = a.Resources! with { ControlOverride = 0 } };
        Assert.Null(EnergyRules.ControlLevel(a)); Assert.True(EnergyRules.Project(a, true).ControlResolutionRequired);
        Assert.Equal("control_resolution_required", EnergyRules.Pay(a, [Policy(1)], false, 0).Error);
        Assert.Null(EnergyRules.ControlLevel(EnergyRules.FirstEchoControl(a)));
        Assert.Equal(0, a.Resources.ControlOverride);
    }
}
