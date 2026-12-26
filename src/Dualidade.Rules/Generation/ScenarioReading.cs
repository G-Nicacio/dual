using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Tudo digitado pelo mestre: a defesa que o alvo usa, o HP dele e o bônus total de quem ataca o NPC. Nada tem valor padrão.
public sealed record ScenarioTarget([property: JsonRequired] int Defense, int? Hp = null);
// Um uso por turno e a manutenção de algo já ativo, cobrada da segunda rodada em diante. São custos de referência, antes de Controle e sobrecarga.
public sealed record ScenarioEnergyUse(int? Cost = null, int? Maintenance = null, bool Vox = false);
public sealed record ScenarioHorizon([property: JsonRequired] int Turns, ScenarioEnergyUse? Energy = null);
public sealed record ScenarioInput(ScenarioTarget? Target = null, int? IncomingAttack = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ScenarioHorizon? Horizon = null);
// Expected soma um golpe por turno. Down[i] é a chance de o HP digitado já ter chegado a zero ao fim do turno i + 1; sem HP digitado não existe.
public sealed record ScenarioWeaponHorizon(decimal Expected, decimal[]? Down, string? DownUnavailable);
public sealed record ScenarioEnergyTurn(int Turn, decimal Maintenance, decimal Cost, decimal Balance);
// Turns traz só as rodadas pagas por inteiro. Stop diz por que a seguinte não fecha.
public sealed record ScenarioEnergy(decimal? Start, ScenarioEnergyTurn[] Turns, string? Stop);
public sealed record ScenarioWeapon(string ModelId, string Version, string Name, EquipmentPlacement Placement, AttributeKind Attribute,
    decimal? Hit, decimal? Critical, decimal? MinimumDamage, decimal? MaximumDamage, decimal? Expected, decimal? ExpectedUpToHp,
    bool NeedsAmmunition, string? Unavailable, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ScenarioWeaponHorizon? Horizon = null);
// Chances de o golpe digitado não acertar. Bloqueio não evita o acerto, só reduz o dano; por isso não tem chance aqui.
public sealed record ScenarioEvasion(decimal Passive, decimal Dodge, decimal Parry);
public sealed record ScenarioDefenses(decimal Passive, decimal Dodge, decimal? Block, decimal Parry, ScenarioEvasion? Evasion);
public sealed record ScenarioReport(decimal HpMaximum, decimal MovementMetres, ScenarioWeapon[]? Weapons, ScenarioDefenses? Defenses, string? DefensesUnavailable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ScenarioEnergy? Energy = null);

// D09-126, 128, 129 e 130: contas do combate para uma ficha integral ainda não criada. Só lê: não rola dado, não soma nota nem ordena ninguém.
public static class ScenarioReading
{
    public const string Version = "scenario-reading-v1";
    // Tetos técnicos do campo digitado, não regra de RPG.
    public const int MaximumNumber = 1_000_000;
    public const int MaximumTurns = 20;
    public const string DownLimit = "horizon_enumeration_limit";
    public const string ArmorUnknown = "scenario_armor_profile_required";

    public static bool Valid(ScenarioInput? input) => input is not null && (input.Target is not null || input.IncomingAttack is not null || input.Horizon?.Energy is not null)
        && (input.Horizon is not { } horizon || horizon.Turns is >= 1 and <= MaximumTurns && (input.Target is not null || horizon.Energy is not null)
            && horizon.Energy is not ({ Cost: null, Maintenance: null } or { Cost: < 1 or > MaximumNumber } or { Maintenance: < 1 or > MaximumNumber }))
        && input.Target is not { Defense: < 0 or > MaximumNumber } && input.Target?.Hp is not (< 1 or > MaximumNumber)
        && input.IncomingAttack is not (< -MaximumNumber or > MaximumNumber);

    public static ScenarioReport Read(SheetState sheet, IReadOnlyList<(EquipmentPlacement Placement, ItemModel Model)> equipped,
        PassiveCombatBonuses bonuses, ScenarioInput input, EquipmentDefenseProfile? armor = null, EquipmentDefenseProfile? shield = null, CampaignState? campaign = null)
    {
        var movement = CombatMath.Movement(sheet, new(new(Guid.Empty, new(0), Version, [])), bonuses);
        var armored = equipped.Any(item => item.Placement == EquipmentPlacement.WornArmor);
        return new(SheetRules.HpMaximum(sheet), movement,
            input.Target is not { } target ? null : equipped.Where(item => item.Placement is EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand && item.Model.Weapon is not null)
                .OrderBy(item => item.Placement).SelectMany(item => item.Model.Weapon!.AllowedAttributes.Distinct().Order().Select(attribute => Weapon(sheet, item.Placement, item.Model, attribute, target, input.Horizon?.Turns))).ToArray(),
            // O combate lê o tipo da armadura no perfil que o mestre preenche, não no item. Sem ele digitado na peça, qualquer número seria chute.
            armored && armor is null ? null : Defenses(sheet, equipped.Any(item => item.Placement == EquipmentPlacement.ShieldHand), bonuses, input.IncomingAttack, armored ? armor : null, shield),
            armored && armor is null ? ArmorUnknown : null,
            input.Horizon is { Energy: { } use } horizon ? Energy(campaign, sheet, use, horizon.Turns) : null);
    }

    // Cada rodada é paga pelo motor de Energy de verdade, na ficha descartada: Limite, Controle, sobrecarga por repetição e talentos da campanha.
    private static ScenarioEnergy Energy(CampaignState? campaign, SheetState sheet, ScenarioEnergyUse use, int turns)
    {
        var category = use.Vox ? EnergyCategory.Vox : EnergyCategory.Conventional;
        EnergyPolicy Policy(string id, int cost, bool maintenance) => new($"{Version}/{id}", id, Version, category, cost, Maintenance: maintenance, Source: Version);
        var (start, paid) = (sheet.CurrentEnergy, new List<ScenarioEnergyTurn>());
        for (var turn = 1; turn <= turns; turn++)
        {
            decimal upkeep = 0, cost = 0;
            if (turn > 1)
                sheet = sheet with { Resources = EnergyRules.NextRound(sheet.Resources!) };
            foreach (var policy in new[] { use.Maintenance is { } kept && turn > 1 ? Policy("upkeep", kept, true) : null, use.Cost is { } spent ? Policy("use", spent, false) : null })
            {
                if (policy is null)
                    continue;
                var outcome = EnergyRules.Pay(campaign, sheet, [policy], false, turn);
                if (!outcome.IsSuccess)
                    return new(start, [.. paid], outcome.Error);
                var debit = sheet.CurrentEnergy!.Value - outcome.Value!.Sheet.CurrentEnergy!.Value;
                (sheet, upkeep, cost) = (outcome.Value.Sheet, policy.Maintenance ? debit : upkeep, policy.Maintenance ? cost : debit);
            }
            paid.Add(new(turn, upkeep, cost, sheet.CurrentEnergy ?? 0));
        }
        return new(start, [.. paid], null);
    }

    private static ScenarioWeapon Weapon(SheetState sheet, EquipmentPlacement placement, ItemModel model, AttributeKind attribute, ScenarioTarget target, int? turns)
    {
        var defense = (decimal)target.Defense;
        // Alvo ao alcance, uma ação, sem crítico ampliado, Eco, resistência ou barreira. O HP máximo só importa para mitigação por fração, que não há aqui.
        var impact = turns is null ? null : new Dictionary<decimal, decimal>();
        var metrics = CandidateMechanicalEvaluation.Weapon(sheet, model, attribute, new(new("master-scenario", Version, "single-attack", EvaluationHorizon.Immediate),
            new(defense, defense, defense, defense), DefenseChoice.None, target.Hp ?? 1, [], [], DistanceMetres: 0, TargetCurrentHp: target.Hp, Crimson: false,
            Echo: ReferenceEcho.Absent, AvailableActions: 1), impact);
        MechanicalMetric? Find(string id) => metrics.SingleOrDefault(metric => metric.Id == id);
        return new(model.Id, model.Version, model.Name, placement, attribute, Find("attack.hit")?.Value, Find("attack.critical")?.Value,
            Find("attack.raw-min")?.Value, Find("attack.raw-max")?.Value, Find("attack.expected")?.Value, Find("attack.expected-capped")?.Value,
            CombatEquipmentRules.RequiresAmmunition(model.Weapon!), Find("attack.expected") is { Value: null } missing ? missing.Limitation : null,
            turns is { } count && Find("attack.expected")?.Value is { } average ? Repeated(average, impact!, target.Hp, count) : null);
    }

    // Golpes independentes contra o mesmo HP, sem cura no meio: soma as chances de cada dano acumulado, turno a turno.
    private static ScenarioWeaponHorizon Repeated(decimal average, Dictionary<decimal, decimal> impact, int? hp, int turns)
    {
        if (hp is not { } life)
            return new(average * turns, null, null);
        var blows = impact.Where(item => item.Key > 0).Select(item => (Damage: (int)Math.Min(life, Numbers.Floor(item.Key)), Chance: (double)item.Value)).ToArray();
        var reach = (int)Math.Min(life, blows.Length == 0 ? 1 : (long)blows.Max(item => item.Damage) * turns + 1);
        // Teto técnico da conta, não regra de RPG.
        if ((long)reach * blows.Length * turns > 5_000_000)
            return new(average * turns, null, DownLimit);
        var (standing, idle, down) = (new double[reach], 1 - blows.Sum(item => item.Chance), new decimal[turns]);
        standing[0] = 1;
        double fallen = 0;
        for (var turn = 0; turn < turns; turn++)
        {
            var next = new double[reach];
            for (var taken = 0; taken < reach; taken++)
            {
                if (standing[taken] == 0)
                    continue;
                next[taken] += standing[taken] * idle;
                foreach (var (damage, chance) in blows)
                    if (taken + damage >= life)
                        fallen += standing[taken] * chance;
                    else
                        next[taken + damage] += standing[taken] * chance;
            }
            (standing, down[turn]) = (next, Math.Round((decimal)Math.Min(1, fallen), 12));
        }
        return new(average * turns, down, null);
    }

    private static ScenarioDefenses Defenses(SheetState sheet, bool shield, PassiveCombatBonuses bonuses, int? incoming, EquipmentDefenseProfile? armor, EquipmentDefenseProfile? own)
    {
        var values = CombatMath.Defense(sheet, armor?.Armor ?? ArmorKind.None, (armor?.DefenseBonus ?? 0) + (shield ? own?.DefenseBonus ?? 0 : 0),
            (armor?.BlockBonus ?? 0) + (shield ? own?.BlockBonus ?? 0 : 0), passiveBonuses: bonuses);
        decimal Evade(int attack, DefenseChoice choice) =>
            Enumerable.Range(1, 20).Count(face => !CombatMath.AttackOutcome(face, face + attack, values, choice, false).Hit) / 20m;
        // O bônus do escudo também mora no perfil: sem ele, o bloqueio fica desconhecido, não menor.
        return new(values.Passive, values.Dodge, shield && own is null ? null : values.Block, values.Parry,
            incoming is not { } attack ? null : new(Evade(attack, DefenseChoice.None), Evade(attack, DefenseChoice.Dodge), Evade(attack, DefenseChoice.Parry)));
    }
}
