using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class CombatMathTests
{
    private static DamageResolution Damage(decimal amount, decimal hit, decimal block) => CombatMath.Damage([new(DamageType.Physical, amount)], [], [], 1000, hit, block).Value!;
    [Fact]
    public void C001_C002_BlockAndPassiveHaveDifferentTieRules()
    {
        Assert.Equal(17, Damage(40, 24, 27).Final); Assert.False(CombatMath.Hit(10, 24, 25));
        Assert.Equal(20, Damage(40, 27, 27).Final); Assert.Equal(40, Damage(40, 28, 27).Final);
        Assert.True(CombatMath.Hit(10, 25, 25)); Assert.False(CombatMath.Hit(1, 1000, 0));
    }
    [Fact]
    public void C003_C004_C013_MixedDamageImmunityBeforeSingleBlockMargin()
    {
        var mixed = CombatMath.Damage([new(DamageType.Physical, 20), new(DamageType.Solar, 80)], [new(DamageType.Solar, Immune: true)], [], 1000, 20, 30).Value!;
        Assert.Equal(0, mixed.Final);
        Assert.Equal(100, CombatMath.Damage([new(DamageType.Physical, 100)], [new(DamageType.Physical, Resistant: true, Vulnerable: true)], [], 1000).Value!.Final);
        Assert.Equal(0, CombatMath.Damage([new(DamageType.Physical, 100)], [new(DamageType.Physical, true, true, true)], [], 1000).Value!.Final);
        var split = CombatMath.Damage([new(DamageType.Physical, 20), new(DamageType.Cursed, 20)], [], [], 1000, 20, 30).Value!;
        Assert.Equal(10, split.Final); Assert.Equal(10, split.Components.Sum(c => c.Amount));
    }
    [Fact]
    public void UnchangedBlockPreservesAllThreeUnitsBeforeFloor()
    {
        DamageComponent[] source = [new(DamageType.Solar, 1), new(DamageType.Physical, 1), new(DamageType.Physical, 1)];
        var unblocked = CombatMath.Damage(source, [], [], 70).Value!;
        var failedBlock = CombatMath.Damage(source, [], [], 70, attackTotal: 21, blockDefense: 20).Value!;
        foreach (var damage in new[] { unblocked, failedBlock })
        {
            Assert.Equal(3m, damage.Final);
            Assert.Equal(0m, damage.Blocked);
            Assert.Equal(0m, damage.Prevented);
            Assert.All(damage.Components, c => Assert.Equal(1m, c.Amount));
        }
        Assert.Equal(1m, CombatMath.Damage(source, [], [], 70, halfBlock: true).Value!.Final);
    }

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(4, 6, false)]
    [InlineData(3, 3, false)]
    public void EffectiveBlockConservesDamageBeforeStrictThreshold(int unit, int marginTwice, bool halfBlock)
    {
        DamageComponent[] source = [new(DamageType.Physical, unit), new(DamageType.Physical, unit),
            new(DamageType.Physical, unit), new(DamageType.Solar, 20), new(DamageType.Cursed, 2, Blockable: false)];
        DamageTrait[] traits = [new(DamageType.Solar, Immune: true)];
        MitigationPolicy[] policies = [new("threshold", "fixture", Type: DamageType.Physical, NullBelowAmount: 3m)];
        var result = CombatMath.Damage(source, traits, policies, 70, attackTotal: 20,
            blockDefense: 20 + marginTwice / 2m, halfBlock: halfBlock);
        Assert.True(result.IsSuccess, result.Error);
        var damage = result.Value!;
        Assert.Equal(3m * unit - 3m, damage.Blocked);
        Assert.Equal(5m, damage.Mitigated);
        Assert.Equal(5m, damage.Final);
        Assert.Equal(new decimal[] { 1, 1, 1, 0, 2 }, damage.Components.Select(c => c.Amount));
    }

    [Fact]
    public void C005_C006_C014_EchoReplacesCriticalAndNaturalTwentyStillCanBeBlocked()
    {
        Assert.Equal(2000, 1000 * CombatMath.CriticalMultiplier(4, true)); Assert.Equal(1500, 1000 * CombatMath.CriticalMultiplier(4, false));
        Assert.True(CombatMath.Hit(20, 20, 100)); Assert.Equal(0, Damage(40, 20, 100).Final);
        var zero = CombatMath.Defense(SheetRules.Create(), ArmorKind.Heavy, 20, 20, 20, true); Assert.Equal(new DefenseValues(0, 0, 0, 0), zero);
        Assert.False(CombatMath.Hit(1, 1000, zero.Passive));
    }
    [Fact]
    public void C008_ArmorUsesCurrentNormativeContributions()
    {
        var sheet = SheetRules.Create(); sheet = sheet with { Attributes = sheet.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Speed ? 1200 : a.Kind == AttributeKind.Constitution ? 300 : 10, NaturalBudgetCost = 0 }).ToArray() };
        Assert.Equal(new decimal[] { 32, 28, 25, 25 }, Enum.GetValues<ArmorKind>().Select(a => CombatMath.Defense(sheet, a).Passive));
        Assert.Equal(40, CombatMath.Defense(sheet, ArmorKind.Heavy).Block);
    }
    [Fact]
    public void GenericMitigationThresholdUsesWholeImpactStrictlyBeforeRounding()
    {
        var policies = new[] { new MitigationPolicy("generic", "fixture", .4m, NullBelowHpFraction: .05m) };
        Assert.Equal(0, CombatMath.Damage([new(DamageType.Physical, 400)], [], policies, 5000).Value!.Final);
        Assert.Equal(300, CombatMath.Damage([new(DamageType.Physical, 500)], [], policies, 6000).Value!.Final);
        Assert.Equal(300, CombatMath.Damage([new(DamageType.Physical, 250), new(DamageType.Cursed, 250)], [], policies, 5000).Value!.Final);
        Assert.Equal(500, CombatMath.Damage([new(DamageType.Cursed, 500, Direct: false)], [], policies, 5000).Value!.Final);
        Assert.Equal(450, CombatMath.Damage([new(DamageType.Physical, 1000)], [], [new("armor", "fixture", .25m), .. policies], 5000).Value!.Final);
    }
    [Fact]
    public void InvalidDamageAndOverflowAreRejected()
    {
        Assert.False(CombatMath.Damage([new(DamageType.Physical, -1)], [], [], 100).IsSuccess);
        Assert.Equal("numeric_overflow", CombatMath.Damage([new(DamageType.Physical, decimal.MaxValue)], [], [], 100, offensiveMultiplier: 2).Error);
    }
}
