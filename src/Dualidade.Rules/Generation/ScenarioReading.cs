using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Tudo digitado pelo mestre: a defesa que o alvo usa, o HP dele e o bônus total de quem ataca o NPC. Nada tem valor padrão.
public sealed record ScenarioTarget([property: JsonRequired] int Defense, int? Hp = null);
public sealed record ScenarioInput(ScenarioTarget? Target = null, int? IncomingAttack = null);
public sealed record ScenarioWeapon(string ModelId, string Version, string Name, EquipmentPlacement Placement, AttributeKind Attribute,
    decimal? Hit, decimal? Critical, decimal? MinimumDamage, decimal? MaximumDamage, decimal? Expected, decimal? ExpectedUpToHp,
    bool NeedsAmmunition, string? Unavailable);
// Chances de o golpe digitado não acertar. Bloqueio não evita o acerto, só reduz o dano; por isso não tem chance aqui.
public sealed record ScenarioEvasion(decimal Passive, decimal Dodge, decimal Parry);
public sealed record ScenarioDefenses(decimal Passive, decimal Dodge, decimal? Block, decimal Parry, ScenarioEvasion? Evasion);
public sealed record ScenarioReport(decimal HpMaximum, decimal MovementMetres, ScenarioWeapon[]? Weapons, ScenarioDefenses? Defenses, string? DefensesUnavailable);

// D09-126, 128 e 129: contas do combate para uma ficha integral ainda não criada. Só lê: não rola dado, não soma nota nem ordena ninguém.
public static class ScenarioReading
{
    public const string Version = "scenario-reading-v1";
    // Tetos técnicos do campo digitado, não regra de RPG.
    public const int MaximumNumber = 1_000_000;
    public const string ArmorUnknown = "scenario_armor_profile_required";

    public static bool Valid(ScenarioInput? input) => input is not null && (input.Target is not null || input.IncomingAttack is not null)
        && input.Target is not { Defense: < 0 or > MaximumNumber } && input.Target?.Hp is not (< 1 or > MaximumNumber)
        && input.IncomingAttack is not (< -MaximumNumber or > MaximumNumber);

    public static ScenarioReport Read(SheetState sheet, IReadOnlyList<(EquipmentPlacement Placement, ItemModel Model)> equipped,
        PassiveCombatBonuses bonuses, ScenarioInput input, EquipmentDefenseProfile? armor = null, EquipmentDefenseProfile? shield = null)
    {
        var movement = CombatMath.Movement(sheet, new(new(Guid.Empty, new(0), Version, [])), bonuses);
        var armored = equipped.Any(item => item.Placement == EquipmentPlacement.WornArmor);
        return new(SheetRules.HpMaximum(sheet), movement,
            input.Target is not { } target ? null : equipped.Where(item => item.Placement is EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand && item.Model.Weapon is not null)
                .OrderBy(item => item.Placement).SelectMany(item => item.Model.Weapon!.AllowedAttributes.Distinct().Order().Select(attribute => Weapon(sheet, item.Placement, item.Model, attribute, target))).ToArray(),
            // O combate lê o tipo da armadura no perfil que o mestre preenche, não no item. Sem ele digitado na peça, qualquer número seria chute.
            armored && armor is null ? null : Defenses(sheet, equipped.Any(item => item.Placement == EquipmentPlacement.ShieldHand), bonuses, input.IncomingAttack, armored ? armor : null, shield),
            armored && armor is null ? ArmorUnknown : null);
    }

    private static ScenarioWeapon Weapon(SheetState sheet, EquipmentPlacement placement, ItemModel model, AttributeKind attribute, ScenarioTarget target)
    {
        var defense = (decimal)target.Defense;
        // Alvo ao alcance, uma ação, sem crítico ampliado, Eco, resistência ou barreira. O HP máximo só importa para mitigação por fração, que não há aqui.
        var metrics = CandidateMechanicalEvaluation.Weapon(sheet, model, attribute, new(new("master-scenario", Version, "single-attack", EvaluationHorizon.Immediate),
            new(defense, defense, defense, defense), DefenseChoice.None, target.Hp ?? 1, [], [], DistanceMetres: 0, TargetCurrentHp: target.Hp, Crimson: false,
            Echo: ReferenceEcho.Absent, AvailableActions: 1));
        MechanicalMetric? Find(string id) => metrics.SingleOrDefault(metric => metric.Id == id);
        return new(model.Id, model.Version, model.Name, placement, attribute, Find("attack.hit")?.Value, Find("attack.critical")?.Value,
            Find("attack.raw-min")?.Value, Find("attack.raw-max")?.Value, Find("attack.expected")?.Value, Find("attack.expected-capped")?.Value,
            CombatEquipmentRules.RequiresAmmunition(model.Weapon!), Find("attack.expected") is { Value: null } missing ? missing.Limitation : null);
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
