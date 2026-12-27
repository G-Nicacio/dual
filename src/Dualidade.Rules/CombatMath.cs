using Dualidade.Domain;

namespace Dualidade.Rules;

// Explicit arithmetic inputs, not a grant or a talent lookup. Default is the existing behavior.
public readonly record struct PassiveCombatBonuses(decimal Dodge = 0, decimal Block = 0, decimal Parry = 0,
    decimal MovementBeforeConditionMultiplier = 0);

public static class CombatMath
{
    public static decimal Mod(SheetState sheet, AttributeKind kind) => SheetRules.Derive(sheet).Value!.Single(a => a.Kind == kind).Modifier;
    public static decimal Attribute(SheetState sheet, AttributeKind kind) => SheetRules.Derive(sheet).Value!.Single(a => a.Kind == kind).Effective;
    public static bool Available(SheetState sheet, AttributeKind kind) => SheetRules.Derive(sheet).Value!.Single(a => a.Kind == kind).Available;
    public static decimal Skill(SheetState sheet, string id, CampaignState? campaign = null, ReviewedCheckContext? context = null) =>
        sheet.Skills.Where(s => s.Id == id).Sum(s => s.Points + s.ExternalBonus) + (id == "instinct" ? RacialCapabilityRules.InstinctBonus(sheet) : 0)
        + (campaign is null ? 0 : (ReviewedStarterTalents.SkillBonuses(campaign, sheet)?.GetValueOrDefault(id) ?? 0) + (id == "instinct" ? RacialTalents.Instinct(campaign, sheet) : 0))
        + (campaign is not null && context is { } scope ? ReviewedStarterTalents.ContextBonus(campaign, sheet, scope, id) : 0);
    public static int Mastery(SheetState sheet, string? id) => sheet.Masteries.FirstOrDefault(m => m.GroupId == id)?.Rank ?? 0;
    public static decimal Distance(Position3 a, Position3 b) => checked((decimal)Math.Sqrt((double)checked((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z))));
    public static DefenseValues Defense(SheetState sheet, ArmorKind armor, decimal bonus = 0, decimal blockBonus = 0, decimal parryBonus = 0, bool unavailable = false, PassiveCombatBonuses passiveBonuses = default)
    {
        if (unavailable) return new(0, 0, 0, 0);
        var speed = Mod(sheet, AttributeKind.Speed); var con = Mod(sheet, AttributeKind.Constitution);
        var passive = armor switch { ArmorKind.None => 11 + speed, ArmorKind.Light => 13 + Numbers.Floor(.75m * speed), ArmorKind.Medium => 15 + Numbers.Floor(.5m * speed), _ => 18 + Numbers.Floor(.5m * con) };
        passive += bonus + Skill(sheet, "instinct");
        return new(passive, passive + Skill(sheet, "reflexes") + passiveBonuses.Dodge,
            passive + con + blockBonus + passiveBonuses.Block,
            passive + Mod(sheet, AttributeKind.Precision) + parryBonus + passiveBonuses.Parry);
    }
    public static decimal Movement(SheetState sheet, Participant participant, PassiveCombatBonuses passiveBonuses = default)
    {
        var conditions = TrwanieRules.Effective(sheet, participant).Conditions ?? [];
        if (!Available(sheet, AttributeKind.Speed) || conditions.Any(c => (c.Restrictions & (ActionRestriction.Movement | ActionRestriction.Body)) != 0) || conditions.Any(c => c.DefinitionId == "grappled")) return 0;
        var amount = Math.Max(0, checked(Math.Max(1, 9 + Mod(sheet, AttributeKind.Speed)) + passiveBonuses.MovementBeforeConditionMultiplier));
        foreach (var condition in conditions) amount = checked(amount * condition.MovementMultiplier);
        return amount;
    }
    public static decimal AttackTotal(int natural, decimal modifier, int rank, decimal accuracy, decimal specialAccuracy,
        decimal physicalPenalty, decimal aimedPenalty, decimal assistance, decimal prone) =>
        natural + modifier + rank + accuracy + specialAccuracy + physicalPenalty + aimedPenalty + assistance + prone;

    public static (bool Hit, bool Critical) AttackOutcome(int natural, decimal total, DefenseValues defenses,
        DefenseChoice defense, bool crimson, int margin = 0)
    {
        var target = defense switch { DefenseChoice.Dodge => defenses.Dodge, DefenseChoice.Parry => defenses.Parry, _ => defenses.Passive };
        var hit = defense is DefenseChoice.Block or DefenseChoice.HalfBlock ? natural != 1 : Hit(natural, total, target);
        return (hit, hit && (natural == 20 || natural >= 19 && crimson || natural >= 20 - margin));
    }

    public static DamageComponent AttackDiceDamage(CombatAttack attack, decimal diceTotal, decimal attribute) =>
        new(attack.Type, attack.DamageBonus == 0 ? checked(diceTotal * attribute / 100) : checked(diceTotal * attribute / 100 * (1 + attack.DamageBonus)), attack.Blockable, Form: attack.Form);
    private static decimal Reduction(MitigationPolicy policy, DamageComponent component) => policy.ByForm is not { } lines ? policy.Reduction
        : (lines.FirstOrDefault(r => r.Form is not null && r.Form == component.Form) ?? lines.FirstOrDefault(r => r.Form is null))?.Fraction ?? 0;

    public static bool Hit(int natural, decimal total, decimal defense) => natural != 1 && (natural == 20 || total >= defense);
    public static decimal CriticalMultiplier(int level, bool echo, decimal extraResistance = 0) => echo ? 1 + 2m / (decimal)Math.Sqrt(level) : 1 + .5m * (1 - extraResistance);
    public static DamageComponent[] Allocate(DamageComponent[] components, decimal total)
    {
        var sum = components.Sum(c => c.Amount); if (sum <= 0) return components.Select(c => c with { Amount = 0 }).ToArray();
        var exact = components.Select(c => total * (c.Amount / sum)).ToArray();
        var values = exact.Select(Numbers.Floor).ToArray(); var remaining = checked((int)(total - values.Sum()));
        foreach (var index in Enumerable.Range(0, values.Length).OrderByDescending(i => exact[i] - values[i]).ThenBy(i => i).Take(remaining)) values[index]++;
        if (total != Numbers.Floor(total)) values[Enumerable.Range(0, values.Length).OrderByDescending(i => exact[i] - values[i]).ThenBy(i => i).First()] += total - Numbers.Floor(total);
        return components.Select((c, i) => c with { Amount = values[i] }).ToArray();
    }
    public static Result<DamageResolution> Damage(DamageComponent[] source, DamageTrait[] traits, MitigationPolicy[] mitigation, decimal hpMaximum,
        decimal? attackTotal = null, decimal? blockDefense = null, bool halfBlock = false, decimal offensiveMultiplier = 1, decimal absorption = 0, decimal persistentAbsorption = 0, decimal blockPierce = 0)
    {
        try
        {
            if (source.Length is < 1 or > 32 || source.Any(c => c is null || c.Amount < 0 || !Enum.IsDefined(c.Type)) || offensiveMultiplier < 0 || absorption < 0 || persistentAbsorption < 0
                || traits.Any(t => t is null || !Enum.IsDefined(t.Type)) || mitigation.Any(m => m is null || m.Reduction is < 0 or > 1 || (m.ByForm ?? []).Any(r => r is null || r.Fraction is < 0 or > 1) || m.FlatReduction < 0 || m.NullBelowAmount < 0 || m.NullBelowHpFraction is < 0 or > 1)) return Result<DamageResolution>.Fail("invalid_combat_damage");
            var gross = source.Sum(c => checked(c.Amount * offensiveMultiplier));
            var incoming = source.Select(c => c with { Amount = checked(c.Amount * offensiveMultiplier) }).ToArray();
            var stages = new List<PreventionStage>();
            void Removed(PreventionKind kind, decimal amount, string? detail = null) { if (amount > 0) stages.Add(new(kind, amount, Detail: detail)); }
            var arriving = incoming.Sum(c => c.Amount);
            incoming = BastionImpactRules.Reduce(incoming, absorption);
            Removed(PreventionKind.Barrier, arriving - incoming.Sum(c => c.Amount), "bastion");
            arriving = incoming.Sum(c => c.Amount);
            incoming = BastionImpactRules.Reduce(incoming, persistentAbsorption);
            Removed(PreventionKind.Barrier, arriving - incoming.Sum(c => c.Amount), "fortress");
            var typed = incoming.Select(c =>
            {
                var matching = traits.Where(t => t.Type == c.Type).ToArray();
                var factor = matching.Any(t => t.Immune) ? 0 : matching.Any(t => t.Resistant) && matching.Any(t => t.Vulnerable) ? 1 : matching.Any(t => t.Resistant) ? .5m : matching.Any(t => t.Vulnerable) ? 1.5m : 1;
                return c with { Amount = checked(c.Amount * factor) };
            }).ToArray();
            // Vulnerabilidade amplifica; não desconta a prevenção de outra parcela.
            Removed(PreventionKind.Resistance, incoming.Select((c, i) => Math.Max(0, c.Amount - typed[i].Amount)).Sum());
            var typedTotal = typed.Sum(c => c.Amount); var blockable = typed.Where(c => c.Blockable).Sum(c => c.Amount);
            var afterBlock = blockable;
            if (halfBlock) afterBlock = blockable / 2;
            else if (attackTotal is { } hit && blockDefense is { } defense && hit <= defense) afterBlock = Math.Max(0, blockable / 2 - (defense - hit));
            // Parte do que o Bloqueio seguraria atravessa a guarda.
            if (blockPierce > 0) afterBlock += (blockable - afterBlock) * blockPierce;
            // Sem redução de bloqueio, preservar os valores exatos: dividir por um
            // total como 3 e multiplicar novamente pode perder precisão antes do floor.
            var components = afterBlock == blockable ? typed
                : typed.Select(c => c.Blockable ? c with { Amount = c.Amount * (afterBlock / blockable) } : c).ToArray();
            // Conservar a soma bloqueável antes das mitigações e do floor, inclusive
            // quando a razão é uma dízima decimal. Nunca transferir para dano imune
            // ou não bloqueável. Corrigir somente o resíduo da representação numérica.
            var residual = afterBlock - components.Where(c => c.Blockable).Sum(c => c.Amount);
            for (var i = components.Length - 1; i >= 0 && residual != 0; i--)
            {
                if (!typed[i].Blockable || typed[i].Amount == 0) continue;
                var old = components[i].Amount;
                var corrected = Math.Clamp(old + Math.Clamp(residual, -old, typed[i].Amount - old), 0, typed[i].Amount);
                components[i] = components[i] with { Amount = corrected };
                residual -= corrected - old;
            }
            if (components.Where(c => c.Blockable).Sum(c => c.Amount) != afterBlock)
                return Result<DamageResolution>.Fail("numeric_overflow");
            var blocked = blockable - afterBlock;
            Removed(PreventionKind.Block, blocked);
            if (mitigation.Any(m => m.FlatReduction > 0) && components.Length > 1) return Result<DamageResolution>.Fail("flat_mitigation_distribution_requires_arbitration");
            foreach (var policy in mitigation)
            {
                var reaching = components.Sum(c => c.Amount);
                components = components.Select(c => (!policy.DirectOnly || c.Direct) && (policy.Type is null || c.Type == policy.Type) ? c with { Amount = checked(Math.Max(0, c.Amount - policy.FlatReduction) * (1 - Reduction(policy, c))) } : c).ToArray();
                Removed(PreventionKind.Mitigation, reaching - components.Sum(c => c.Amount), policy.Id);
            }
            var mitigated = components.Sum(c => c.Amount);
            foreach (var policy in mitigation)
            {
                // O limiar avalia o impacto inteiro elegível; nunca cada parcela isoladamente.
                var eligible = components.Where(c => (!policy.DirectOnly || c.Direct) && (policy.Type is null || c.Type == policy.Type)).Sum(c => c.Amount);
                if (policy.NullBelowAmount is { } absolute && eligible < absolute || policy.NullBelowHpFraction is { } fraction && eligible < fraction * hpMaximum)
                {
                    Removed(PreventionKind.Mitigation, eligible, policy.Id);
                    components = components.Select(c => (!policy.DirectOnly || c.Direct) && (policy.Type is null || c.Type == policy.Type) ? c with { Amount = 0 } : c).ToArray();
                }
            }
            var final = Numbers.Floor(components.Sum(c => c.Amount));
            return Result<DamageResolution>.Success(new(gross, typedTotal, blocked, mitigated, gross - final, final, Allocate(components, final),
                stages.Count == 0 ? null : stages.ToArray()));
        }
        catch (OverflowException) { return Result<DamageResolution>.Fail("numeric_overflow"); }
    }
}
