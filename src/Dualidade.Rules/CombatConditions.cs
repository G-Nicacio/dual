using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatConditions
{
    public static ConditionInstance Normalize(ConditionInstance c) => c.DefinitionId switch
    {
        "stunned" or "unconscious" => c with { Restrictions = c.Restrictions | ActionRestriction.Main | ActionRestriction.Bonus | ActionRestriction.Movement | ActionRestriction.Reaction | ActionRestriction.Body },
        "paralyzed" => c with { Restrictions = c.Restrictions | ActionRestriction.Movement | ActionRestriction.Body },
        "immobilized" or "grappled" => c with { Restrictions = c.Restrictions | ActionRestriction.Movement },
        "silenced" => c with { Restrictions = c.Restrictions | ActionRestriction.Speech },
        "slowed" => c with { MovementMultiplier = .5m },
        "exhausted" => c with { MovementMultiplier = .75m, PhysicalPenalty = -3 },
        "disoriented" or "pain" => c with { PhysicalPenalty = -3 },
        "blind" => c with { PhysicalPenalty = -5 },
        "dazzled" => c with { PhysicalPenalty = -3 },
        "bleeding" => c with { PeriodicHpFraction = c.Grade == 1 ? .01m : c.Grade == 2 ? .03m : .05m, PeriodicType = DamageType.Physical },
        _ => c
    };
}
