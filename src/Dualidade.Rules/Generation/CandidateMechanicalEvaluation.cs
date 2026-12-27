using System.Numerics;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum MetricCoverage { Complete, Partial, Unknown, NotApplicable }
public enum EvaluationHorizon { Immediate, Short, Sustained }
public enum ReferenceEcho { Unknown, Absent, EstablishedAndEligible, AuthorizedFirst }

public sealed record EvaluationReference(string Id, string Version, string Context, EvaluationHorizon Horizon);
public sealed record MechanicalMetric(string Id, string Unit, EvaluationReference Reference, decimal? Value,
    MetricCoverage Coverage, string Source, string? Limitation = null);

public sealed record ReferenceAttackScenario(EvaluationReference Reference, DefenseValues Defenses,
    DefenseChoice Defense, decimal TargetHpMaximum, IReadOnlyList<DamageTrait> Traits,
    IReadOnlyList<MitigationPolicy> Mitigations, decimal? DistanceMetres = null, decimal? TargetCurrentHp = null,
    bool? Crimson = null, ReferenceEcho Echo = ReferenceEcho.Unknown, decimal CriticalResistance = 0,
    decimal AccuracyContext = 0, decimal ImmediateBarrier = 0, decimal PersistentBarrier = 0,
    int? AvailableActions = null, int OperationLimit = 120_000, string? UnmodeledConditions = null);

public sealed record ReferenceDefenseScenario(EvaluationReference Reference, ArmorKind Armor,
    DefenseChoice Defense = DefenseChoice.None, decimal DefenseBonus = 0, decimal ShieldBlockBonus = 0,
    decimal ParryBonus = 0, decimal? AttackerAccuracy = null, DamageComponent[]? IncomingDamage = null,
    DamageTrait[]? Traits = null, MitigationPolicy[]? Mitigations = null, decimal? Recovery = null,
    decimal? ImmediateBarrier = null, bool AttributesAvailable = true, string? UnmodeledConditions = null, decimal? IncomingAttackTotal = null);

public sealed record ReferenceEnergyStep(int Round, EnergyPolicy Policy);
public sealed record ReferenceEnergyPlan(EvaluationReference Reference, IReadOnlyList<ReferenceEnergyStep> Steps,
    int Rounds, int? RemainingUses = null, bool DynamicCosts = false, bool RequiresMaintenance = false,
    int OperationLimit = 4096, bool UsageLimitKnown = false);

public static class CandidateMechanicalEvaluation
{
    public const string Version = "g09-06a-1";

    public static IReadOnlyList<MechanicalMetric> Attack(CandidateBuildPreview build, CombatAttack attack,
        ReferenceAttackScenario scenario, string? weaponSlot = null)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(attack);
        ArgumentNullException.ThrowIfNull(scenario);
        if (Invalid(scenario))
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "invalid_attack_reference");

        var sheet = build.Foundation.Project();
        if (weaponSlot is not null)
        {
            var item = build.Equipment.Selected?.Items.SingleOrDefault(entry => entry.Slot == weaponSlot);
            if (item?.ModelSnapshot is not { } model || item.OffensiveAttribute?.Chosen is not { } attribute)
                return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "weapon_or_offensive_attribute_not_selected");
            if (item.Placement is not (EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand))
                return UnavailableAttack(scenario.Reference, MetricCoverage.NotApplicable, "weapon_not_equipped");
            var bound = CombatEquipmentRules.BindModel(sheet, attack with { Attribute = attribute }, model);
            if (!bound.IsSuccess)
                return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, bound.Error!);
            attack = bound.Value!;
        }
        else if (attack.WeaponId is not null || attack.RequiresAmmunition)
        {
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "weapon_reference_not_bound");
        }

        return Resolved(sheet, build.Resources.Conditions, build.Foundation.Attributes.Identity.Exceptions.HasFlag(CandidateIdentityException.FirstEcho), attack, scenario);
    }

    // Ficha integral já montada, com a arma escolhida pelo plano de equipamento. Mesma conta da avaliação do candidato.
    public static IReadOnlyList<MechanicalMetric> Weapon(SheetState sheet, ItemModel model, AttributeKind attribute, ReferenceAttackScenario scenario) =>
        Weapon(sheet, model, attribute, scenario, null);

    // impact recebe a chance de cada dano final de um golpe que acertou, na mesma enumeração da média. Só vale quando a média saiu.
    internal static IReadOnlyList<MechanicalMetric> Weapon(SheetState sheet, ItemModel model, AttributeKind attribute, ReferenceAttackScenario scenario, Dictionary<decimal, decimal>? impact)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(scenario);
        if (Invalid(scenario))
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "invalid_attack_reference");
        var bound = CombatEquipmentRules.BindModel(sheet, new(model.Id, model.Name, model.Source, model.Version, attribute, []), model);
        return bound.IsSuccess ? Resolved(sheet, [], sheet.Secrets.Access?.FirstEcho == true, bound.Value!, scenario, impact)
            : UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, bound.Error!);
    }

    private static bool Invalid(ReferenceAttackScenario scenario) =>
        scenario.OperationLimit < 1 || scenario.TargetHpMaximum <= 0 || scenario.TargetCurrentHp < 0
        || scenario.TargetCurrentHp > scenario.TargetHpMaximum || scenario.CriticalResistance is < 0 or > 1
        || scenario.DistanceMetres < 0 || scenario.AvailableActions < 0 || scenario.ImmediateBarrier < 0
        || scenario.PersistentBarrier < 0 || scenario.Traits is null || scenario.Mitigations is null
        || scenario.Defenses is null || scenario.Defense is not (DefenseChoice.None or DefenseChoice.Block or DefenseChoice.HalfBlock
            or DefenseChoice.Parry or DefenseChoice.Dodge);

    private static IReadOnlyList<MechanicalMetric> Resolved(SheetState sheet, IReadOnlyList<ConditionInstance> conditions, bool firstEcho,
        CombatAttack attack, ReferenceAttackScenario scenario, Dictionary<decimal, decimal>? impact = null)
    {
        if (attack.Strahl is not null)
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "strahl_requires_joint_execution_context");
        if (!Enum.IsDefined(attack.Attribute) || !CombatMath.Available(sheet, attack.Attribute))
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "offensive_attribute_unavailable");
        if (scenario.DistanceMetres > attack.ReachMetres || scenario.AvailableActions == 0
            || conditions.Any(condition => (attack.RequiresBody && condition.Restrictions.HasFlag(ActionRestriction.Body))
                || (attack.RequiresSpeech && condition.Restrictions.HasFlag(ActionRestriction.Speech))))
            return UnavailableAttack(scenario.Reference, MetricCoverage.NotApplicable, "attack_unavailable_in_reference");
        if (attack.Dice is null || attack.Dice.Any(term => term is null || term.Count < 1 || term.Sides < 1)
            || attack.FixedDamage?.Any(part => part is null || part.Amount < 0 || !Enum.IsDefined(part.Type)) == true)
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "invalid_attack_damage_definition");
        if (scenario.Echo is ReferenceEcho.AuthorizedFirst or ReferenceEcho.EstablishedAndEligible
            && (!attack.EchoEligible || attack.Area || (scenario.Echo == ReferenceEcho.EstablishedAndEligible
                && !firstEcho)))
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "echo_context_not_eligible");

        try
        {
            return EvaluateAttack(conditions, sheet, attack, scenario, impact);
        }
        catch (OverflowException)
        {
            return UnavailableAttack(scenario.Reference, MetricCoverage.Unknown, "numeric_overflow");
        }
    }

    private static IReadOnlyList<MechanicalMetric> EvaluateAttack(IReadOnlyList<ConditionInstance> conditions, SheetState sheet,
        CombatAttack attack, ReferenceAttackScenario scenario, Dictionary<decimal, decimal>? impact)
    {
        var reference = scenario.Reference;
        var metrics = new List<MechanicalMetric>();
        var penalty = attack.Attribute <= AttributeKind.Precision ? conditions.Sum(condition => condition.PhysicalPenalty) : 0;
        var modifier = CombatMath.Mod(sheet, attack.Attribute);
        var rank = attack.MasteryRank;
        // Sem distância no cenário, nenhuma regra de posição da arma entra na conta.
        var situational = scenario.DistanceMetres is { } metres ? ItemMechanicsRules.Accuracy(attack, metres, scenario.Defense, false) : 0;
        var rolls = Enumerable.Range(1, 20).Select(face =>
        {
            var total = CombatMath.AttackTotal(face, modifier, rank, attack.AccuracyBonus, situational, penalty, 0, scenario.AccuracyContext, 0);
            return (Total: total, Outcome: CombatMath.AttackOutcome(face, total, scenario.Defenses, scenario.Defense, scenario.Crimson == true));
        }).ToArray();
        var partial = scenario.DistanceMetres is null || scenario.AvailableActions is null
            || !string.IsNullOrWhiteSpace(scenario.UnmodeledConditions)
            || attack.RequiredRegions is { Length: > 0 } || attack.EnergyPolicyIds is { Length: > 0 };
        metrics.Add(Metric("attack.action-opportunities", "actions", reference, scenario.AvailableActions,
            scenario.AvailableActions is null ? MetricCoverage.Unknown : MetricCoverage.Complete));
        var hitCoverage = partial ? MetricCoverage.Partial : MetricCoverage.Complete;
        var hitLimit = partial ? "range, actions, requirements or declared conditions need context" : null;
        metrics.Add(Metric("attack.hit", "probability", reference, rolls.Count(roll => roll.Outcome.Hit) / 20m, hitCoverage, hitLimit));
        metrics.Add(Metric("attack.critical", "probability", reference, rolls.Count(roll => roll.Outcome.Critical) / 20m,
            scenario.Crimson is null ? MetricCoverage.Partial : hitCoverage,
            scenario.Crimson is null ? "crimson status unknown; ordinary critical only" : hitLimit));

        var attribute = CombatMath.Attribute(sheet, attack.Attribute);
        var raw = (attack.FixedDamage ?? []).Sum(part => part.Amount);
        var min = attack.Dice.Sum(term => (long)term.Count);
        var max = attack.Dice.Sum(term => (long)term.Count * term.Sides);
        metrics.Add(Metric("attack.raw-min", "hp", reference, raw + min * attribute / 100, MetricCoverage.Complete));
        metrics.Add(Metric("attack.raw-max", "hp", reference, raw + max * attribute / 100, MetricCoverage.Complete));
        var operationLimit = scenario.OperationLimit;
        var distribution = DiceDistribution(attack.Dice, ref operationLimit);
        if (distribution is null || (long)distribution.Length * 40 > operationLimit)
        {
            metrics.Add(Metric("attack.expected", "hp", reference, null, MetricCoverage.Unknown, "damage_enumeration_limit"));
            return metrics.AsReadOnly();
        }

        var combinations = distribution.Aggregate(BigInteger.Zero, static (sum, count) => sum + count);
        decimal expected = 0, capped = 0;
        var damagePartial = partial || scenario.Crimson is null || scenario.Echo == ReferenceEcho.Unknown && attack.EchoEligible
            || attack.OnHitConditions is { Length: > 0 } || attack.AnatomyCompatible;
        foreach (var (total, outcome) in rolls)
        {
            if (!outcome.Hit)
                continue;

            for (var index = 0; index < distribution.Length; index++)
            {
                if (distribution[index].IsZero)
                    continue;
                var components = (attack.FixedDamage ?? []).ToList();
                if (attack.Dice.Length > 0)
                    components.Add(CombatMath.AttackDiceDamage(attack, index, attribute));
                if (components.Count == 0)
                    continue;
                var probability = Probability(distribution[index], combinations) / 20m;
                var echoChance = outcome.Critical ? scenario.Echo switch
                {
                    ReferenceEcho.AuthorizedFirst => 1m,
                    ReferenceEcho.EstablishedAndEligible => .25m,
                    _ => 0
                } : 0;
                if (!Resolve(components, total, outcome.Critical, false, probability * (1 - echoChance))
                    || !Resolve(components, total, outcome.Critical, true, probability * echoChance))
                {
                    metrics.Add(Metric("attack.expected", "hp", reference, null, MetricCoverage.Unknown, "damage_requires_engine_arbitration"));
                    return metrics.AsReadOnly();
                }
            }
        }

        var damageCoverage = damagePartial ? MetricCoverage.Partial : MetricCoverage.Complete;
        var limitation = damagePartial ? "conditional numerical damage only; unresolved combat effects or windows" : null;
        metrics.Add(Metric("attack.expected", "hp", reference, expected, damageCoverage, limitation));
        metrics.Add(Metric("attack.expected-capped", "hp", reference, scenario.TargetCurrentHp is null ? null : capped,
            scenario.TargetCurrentHp is null ? MetricCoverage.Unknown : damageCoverage,
            scenario.TargetCurrentHp is null ? "target current hp unknown" : "capped by stated HP; does not execute impact or death checks"));
        return metrics.AsReadOnly();

        bool Resolve(List<DamageComponent> parts, decimal total, bool critical, bool echo, decimal probability)
        {
            if (probability == 0)
                return true;
            var input = echo ? parts.Select(part => part with { Type = DamageType.Primordial }).ToArray() : parts.ToArray();
            var damage = CombatMath.Damage(input, scenario.Traits.ToArray(), scenario.Mitigations.ToArray(),
                scenario.TargetHpMaximum, total, scenario.Defense == DefenseChoice.Block ? scenario.Defenses.Block : null,
                scenario.Defense == DefenseChoice.HalfBlock, critical ? CombatMath.CriticalMultiplier(sheet.Level, echo, scenario.CriticalResistance) : 1,
                scenario.ImmediateBarrier, scenario.PersistentBarrier);
            if (!damage.IsSuccess)
                return false;
            expected += probability * damage.Value!.Final;
            if (impact is not null)
                impact[damage.Value.Final] = impact.GetValueOrDefault(damage.Value.Final) + probability;
            if (scenario.TargetCurrentHp is { } hp)
                capped += probability * Math.Min(hp, damage.Value.Final);
            return true;
        }
    }

    public static IReadOnlyList<MechanicalMetric> Defense(CandidateBuildPreview build, ReferenceDefenseScenario scenario)
    {
        var reference = scenario.Reference;
        var sheet = build.Foundation.Project();
        var metrics = new List<MechanicalMetric>
        {
            Metric("defense.hp-max", "hp", reference, build.Resources.HpMaximum, MetricCoverage.Complete),
            Metric("defense.hp-current", "hp", reference, build.Resources.CurrentHp, MetricCoverage.Complete)
        };
        var equipped = build.Equipment.Selected?.Items ?? [];
        var armor = equipped.FirstOrDefault(item => item.Placement == EquipmentPlacement.WornArmor);
        var shield = equipped.FirstOrDefault(item => item.Placement == EquipmentPlacement.ShieldHand);
        var coverage = scenario.AttributesAvailable && (scenario.Armor == ArmorKind.None || armor is not null)
            && string.IsNullOrWhiteSpace(scenario.UnmodeledConditions) ? MetricCoverage.Complete : MetricCoverage.Partial;
        try
        {
            var defense = CombatMath.Defense(sheet, armor is null ? ArmorKind.None : scenario.Armor, scenario.DefenseBonus,
                shield is null ? 0 : scenario.ShieldBlockBonus, scenario.ParryBonus, !scenario.AttributesAvailable);
            if (scenario.AttributesAvailable)
            {
                metrics.Add(Metric("defense.passive", "threshold", reference, defense.Passive, coverage));
                metrics.Add(Metric("defense.dodge", "threshold", reference, defense.Dodge, coverage));
                metrics.Add(Metric("defense.block", "threshold", reference, defense.Block, coverage));
                metrics.Add(Metric("defense.parry", "threshold", reference, defense.Parry, coverage));
            }
            if (scenario.AttackerAccuracy is { } accuracy && scenario.AttributesAvailable)
                metrics.Add(Metric("defense.avoidance", "probability", reference, Enumerable.Range(1, 20)
                    .Count(face => !CombatMath.AttackOutcome(face, face + accuracy, defense, scenario.Defense, false).Hit) / 20m, coverage));
            else
                metrics.Add(Metric("defense.avoidance", "probability", reference, null, MetricCoverage.Unknown, "attack accuracy or defense unavailable"));
            metrics.Add(Metric("defense.shield-integrity", "integrity", reference, shield?.Integrity,
                shield is null ? MetricCoverage.NotApplicable : MetricCoverage.Complete));
            metrics.Add(Metric("defense.armor-integrity", "integrity", reference, armor?.Integrity,
                armor is null ? MetricCoverage.NotApplicable : MetricCoverage.Complete));
            metrics.Add(Metric("defense.recovery", "hp", reference, scenario.Recovery,
                scenario.Recovery is null ? MetricCoverage.Unknown : coverage));
            var policies = (scenario.Mitigations ?? []).ToList();
            if (armor?.ModelSnapshot is { } armorModel && ItemMechanicsRules.Armor(armorModel, "reference-armor") is { } armorPolicy)
                policies.Add(armorPolicy with { Source = armor.Source });
            var participant = new Participant(new(Guid.Empty, new(0), "reference", []), Conditions: build.Resources.Conditions.ToArray());
            metrics.Add(Metric("mobility.base", "metres", reference, CombatMath.Movement(sheet, participant), MetricCoverage.Complete,
                "before load and arena adjustments"));
            metrics.Add(Metric("mobility.carried-weight", "kg", reference, build.Equipment.Selected?.WeightKg,
                build.Equipment.Selected is null ? MetricCoverage.Unknown : MetricCoverage.Complete));
            var impact = scenario.IncomingDamage is { Length: > 0 } incoming
                ? CombatMath.Damage(incoming, scenario.Traits ?? [], policies.ToArray(), build.Resources.HpMaximum,
                    attackTotal: scenario.IncomingAttackTotal, blockDefense: scenario.Defense == DefenseChoice.Block ? defense.Block : null,
                    halfBlock: scenario.Defense == DefenseChoice.HalfBlock, absorption: scenario.ImmediateBarrier ?? 0)
                : null;
            var assumed = scenario.ImmediateBarrier is null || scenario.Defense == DefenseChoice.Block && scenario.IncomingAttackTotal is null
                ? MetricCoverage.Partial : coverage;
            metrics.Add(Metric("defense.reference-damage", "hp", reference, impact?.IsSuccess == true ? impact.Value!.Final : null,
                impact?.IsSuccess == true ? assumed : MetricCoverage.Unknown, impact?.Error ?? (assumed == MetricCoverage.Partial ? "conditional reference impact; some defenses not modeled" : null)));
        }
        catch (OverflowException)
        {
            metrics.Add(Metric("defense.reference-damage", "hp", reference, null, MetricCoverage.Unknown, "numeric_overflow"));
        }
        return metrics.AsReadOnly();
    }

    public static IReadOnlyList<MechanicalMetric> Sustainability(CandidateBuildPreview build, ReferenceEnergyPlan plan)
    {
        var reference = plan.Reference;
        var energy = build.Resources.Energy;
        var metrics = new List<MechanicalMetric>();
        foreach (var (id, value, unit) in new (string, decimal?, string)[]
        {
            ("energy.stock", energy?.Stock, "energy"), ("energy.protected", energy?.Protected, "energy"),
            ("energy.reserve", energy?.Reserve, "energy"), ("energy.balance", build.Resources.CurrentEnergy, "energy"),
            ("energy.limit", energy?.Limit, "energy"), ("energy.control", build.Resources.Control, "fraction")
        })
            metrics.Add(Metric(id, unit, reference, value, value is null ? MetricCoverage.Unknown : MetricCoverage.Complete));

        if (energy is null || build.Resources.CurrentEnergy is not { } balance || plan.DynamicCosts
            || plan.Rounds < 1 || plan.OperationLimit < 1 || plan.RemainingUses < 0 || plan.Steps is null
            || plan.Steps.Any(step => step.Policy is null || step.Round < 1 || step.Round > plan.Rounds
                || step.Policy.Origin != EnergyOrigin.Own || step.Policy.VitalPayment
                || !EnergyRules.ValidatePolicy(step.Policy).IsSuccess)
            || plan.RequiresMaintenance && !plan.Steps.Any(step => step.Policy.Maintenance)
            || EnergyRules.NeedsOverloadResolution(build.Resources.InitialState))
        {
            metrics.Add(Metric("energy.uses", "uses", reference, null, MetricCoverage.Unknown, "incomplete_or_dynamic_energy_plan"));
            return metrics.AsReadOnly();
        }

        var state = build.Resources.InitialState;
        var round = 1;
        var uses = 0;
        var operations = 0;
        decimal spent = 0, maintenance = 0;
        decimal? immediate = null;
        string? stop = null;
        var resultCoverage = plan.RemainingUses.HasValue || plan.UsageLimitKnown ? MetricCoverage.Complete : MetricCoverage.Partial;
        if (resultCoverage == MetricCoverage.Partial)
            stop = "usage_limit_not_confirmed";
        try
        {
            foreach (var step in plan.Steps.OrderBy(step => step.Round))
            {
                if ((long)operations + step.Round - round + 1 > plan.OperationLimit)
                {
                    resultCoverage = MetricCoverage.Partial;
                    stop = "energy_operation_limit";
                    break;
                }
                operations += step.Round - round + 1;
                while (round < step.Round)
                {
                    state = EnergyRules.NextRound(state);
                    round++;
                }
                var cost = EnergyRules.Cost(step.Policy, energy, EnergyRules.OverloadFor(state, step.Policy));
                if (!step.Policy.Maintenance)
                    immediate ??= cost;
                if (!step.Policy.Maintenance && uses >= plan.RemainingUses) { stop = "usage_limit"; break; }
                if (!step.Policy.IgnoreLimit && cost > energy.Limit) { stop = "energy_limit_exceeded"; break; }
                if (cost > balance) { stop = "insufficient_energy"; break; }
                balance -= cost;
                spent += cost;
                if (step.Policy.Maintenance)
                    maintenance += cost;
                else
                    uses++;
                if (cost > 0 && !step.Policy.Maintenance && step.Policy.SurchargeApplies)
                    state = state with { ManifestationOverloads = EnergyRules.UpdateOverload(state, step.Policy) };
            }
        }
        catch (Exception error) when (error is OverflowException or InvalidOperationException)
        {
            stop = "energy_cost_unavailable";
            resultCoverage = MetricCoverage.Partial;
        }

        metrics.Add(Metric("energy.immediate-cost", "energy", reference, immediate,
            immediate is null ? MetricCoverage.NotApplicable : MetricCoverage.Complete));
        metrics.Add(Metric("energy.uses", "uses", reference, uses, resultCoverage, stop));
        metrics.Add(Metric("energy.spent", "energy", reference, spent, resultCoverage, stop));
        metrics.Add(Metric("energy.maintenance", "energy", reference, maintenance, resultCoverage, stop));
        return metrics.AsReadOnly();
    }

    private static BigInteger[]? DiceDistribution(DiceTerm[] terms, ref int operations)
    {
        BigInteger[] result = [BigInteger.One];
        foreach (var term in terms)
        {
            for (var die = 0; die < term.Count; die++)
            {
                if ((long)result.Length + term.Sides > operations)
                    return null;
                var next = new BigInteger[result.Length + term.Sides];
                var window = BigInteger.Zero;
                for (var sum = 1; sum < next.Length; sum++)
                {
                    if (sum - 1 < result.Length)
                        window += result[sum - 1];
                    if (sum - term.Sides - 1 is var exit && exit >= 0 && exit < result.Length)
                        window -= result[exit];
                    next[sum] = window;
                }

                operations -= next.Length;
                result = next;
            }
        }
        return result;
    }

    private static decimal Probability(BigInteger count, BigInteger total) =>
        (decimal)(count * BigInteger.Pow(10, 24) / total) / 1_000_000_000_000_000_000_000_000m;

    private static IReadOnlyList<MechanicalMetric> UnavailableAttack(EvaluationReference reference, MetricCoverage coverage, string reason) =>
        Array.AsReadOnly(new[] { Metric("attack.hit", "probability", reference, null, coverage, reason),
            Metric("attack.critical", "probability", reference, null, coverage, reason),
            Metric("attack.expected", "hp", reference, null, coverage, reason) });

    private static MechanicalMetric Metric(string id, string unit, EvaluationReference reference, decimal? value,
        MetricCoverage coverage, string? limitation = null) => new(id, unit, reference, value, coverage, Version, limitation);
}
