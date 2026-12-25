using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class PassiveCombatBonusTests
{
    private static Participant ParticipantWith(params ConditionInstance[] conditions) =>
        new(new CombatProfile(Guid.NewGuid(), new Position3(0), "synthetic", []), Conditions: conditions);

    [Fact]
    public void SeparateDefenseBonusesDoNotAlterPassiveOrOtherDefenses()
    {
        var sheet = SheetRules.Create();
        foreach (var armor in Enum.GetValues<ArmorKind>())
        {
            var baseline = CombatMath.Defense(sheet, armor);
            Assert.Equal(baseline with { Dodge = baseline.Dodge + 2 },
                CombatMath.Defense(sheet, armor, passiveBonuses: new(Dodge: 2)));
            Assert.Equal(baseline with { Block = baseline.Block + 2 },
                CombatMath.Defense(sheet, armor, passiveBonuses: new(Block: 2)));
            Assert.Equal(baseline with { Parry = baseline.Parry + 2 },
                CombatMath.Defense(sheet, armor, passiveBonuses: new(Parry: 2)));
        }
    }

    [Fact]
    public void ExplicitBonusesComposeWithExistingDefenseInputsWithoutOverwritingThem()
    {
        var sheet = SheetRules.Create();
        var baseline = CombatMath.Defense(sheet, ArmorKind.Medium, 3, 4, 5);
        var result = CombatMath.Defense(sheet, ArmorKind.Medium, 3, 4, 5, passiveBonuses: new(2, 2, 2));
        Assert.Equal(new DefenseValues(baseline.Passive, baseline.Dodge + 2, baseline.Block + 2, baseline.Parry + 2), result);
        Assert.Equal(new DefenseValues(0, 0, 0, 0),
            CombatMath.Defense(sheet, ArmorKind.Medium, 3, 4, 5, true, new(2, 2, 2)));
    }

    [Fact]
    public void DodgeAndParryUseTheirOwnThresholdAndBlockUsesItsOwnDamageMargin()
    {
        var sheet = SheetRules.Create();
        var baseline = CombatMath.Defense(sheet, ArmorKind.None);
        var improved = CombatMath.Defense(sheet, ArmorKind.None, passiveBonuses: new(2, 2, 2));
        Assert.True(CombatMath.AttackOutcome(10, baseline.Dodge, baseline, DefenseChoice.Dodge, false).Hit);
        Assert.False(CombatMath.AttackOutcome(10, baseline.Dodge, improved, DefenseChoice.Dodge, false).Hit);
        Assert.True(CombatMath.AttackOutcome(10, baseline.Parry, baseline, DefenseChoice.Parry, false).Hit);
        Assert.False(CombatMath.AttackOutcome(10, baseline.Parry, improved, DefenseChoice.Parry, false).Hit);
        Assert.True(CombatMath.AttackOutcome(10, baseline.Passive, improved, DefenseChoice.None, false).Hit);
        Assert.True(CombatMath.AttackOutcome(20, baseline.Dodge, improved, DefenseChoice.Dodge, false).Hit);
        DamageComponent[] incoming = [new(DamageType.Physical, 40)];
        Assert.Equal(20m, CombatMath.Damage(incoming, [], [], 1000, baseline.Block, baseline.Block).Value!.Final);
        Assert.Equal(18m, CombatMath.Damage(incoming, [], [], 1000, baseline.Block, improved.Block).Value!.Final);
    }

    [Fact]
    public void ExplicitMovementInputIncreasesBaseAndIsIndependentOfDefenseInputs()
    {
        var sheet = SheetRules.Create();
        var participant = ParticipantWith();
        Assert.Equal(9m, CombatMath.Movement(sheet, participant));
        Assert.Equal(11m, CombatMath.Movement(sheet, participant, new(MovementBeforeConditionMultiplier: 2)));
        Assert.Equal(9m, CombatMath.Movement(sheet, participant, new(2, 2, 2)));
        Assert.Equal(CombatMath.Defense(sheet, ArmorKind.None),
            CombatMath.Defense(sheet, ArmorKind.None, passiveBonuses: new(MovementBeforeConditionMultiplier: 2)));
    }

    [Fact]
    public void ExplicitPreMultiplierMovementInputIsSubjectToExistingMultipliers()
    {
        var sheet = SheetRules.Create();
        var participant = ParticipantWith(new ConditionInstance("slow", "slow", "synthetic", MovementMultiplier: .5m));
        Assert.Equal(4.5m, CombatMath.Movement(sheet, participant));
        Assert.Equal(5.5m, CombatMath.Movement(sheet, participant, new(MovementBeforeConditionMultiplier: 2)));
    }

    [Fact]
    public void MovementInputCannotBypassExistingRestrictions()
    {
        var sheet = SheetRules.Create();
        foreach (var condition in new[]
        {
            new ConditionInstance("stop", "stop", "synthetic", Restrictions: ActionRestriction.Movement),
            new ConditionInstance("body", "body", "synthetic", Restrictions: ActionRestriction.Body),
            new ConditionInstance("grapple", "grappled", "synthetic"),
            new ConditionInstance("zero", "zero", "synthetic", MovementMultiplier: 0)
        })
            Assert.Equal(0m, CombatMath.Movement(sheet, ParticipantWith(condition), new(MovementBeforeConditionMultiplier: 2)));
    }
}
