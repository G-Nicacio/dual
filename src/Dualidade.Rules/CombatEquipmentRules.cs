using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatEquipmentRules
{
    public static bool RequiresAmmunition(WeaponDefinition weapon) => weapon.Family is "bows" or "crossbows" or "firearms";

    public static RacialMaterialization? MaterializedSource(CampaignState state, CombatAttack attack) =>
        attack.AmmunitionItemId is { } ammo ? RacialCapabilityRules.Materialized(state, ammo) ?? (attack.WeaponId is { } weapon ? RacialCapabilityRules.Materialized(state, weapon) : null)
            : attack.WeaponId is { } fallbackWeapon ? RacialCapabilityRules.Materialized(state, fallbackWeapon) : null;
    public static Result<CombatAttack> BindWeapon(CampaignState state, Guid actor, CombatAttack attack)
    {
        var usable = CombatValidation.Equipment(state, actor, attack.WeaponId, ItemKind.Weapon);
        if (!usable.IsSuccess) return Result<CombatAttack>.Fail(usable.Error!);
        var item = state.Assets!.Items!.Single(i => i.Id == attack.WeaponId);
        var model = state.Assets.Catalog!.Items!.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
        if (!(attack.AmmunitionItemId is { } made && RacialCapabilityRules.Materialized(state, made) is not null) && !ItemMechanicsRules.Feeds(state.Assets, model, attack.AmmunitionItemId))
            return Result<CombatAttack>.Fail("combat_ammunition_unavailable");
        return BindModel(CombatValidation.Sheet(state, actor), attack, model, MaterializedSource(state, attack) is not null);
    }

    internal static Result<CombatAttack> BindModel(SheetState sheet, CombatAttack attack, ItemModel model, bool materialized = false)
    {
        if (model.Weapon is not { } data || !data.AllowedAttributes.Contains(attack.Attribute) || data.Dice.Length != 1)
            return Result<CombatAttack>.Fail("weapon_profile_requires_arbitration");
        var rank = CombatMath.Mastery(sheet, data.Family);
        return ItemMechanicsRules.Bind(sheet, attack with
        {
            Dice = data.Dice.Select(d => d with { Count = checked(d.Count + Math.Min(rank, 3)) }).ToArray(),
            FixedDamage = [],
            MasteryId = data.Family,
            ReachMetres = data.ReachMetres,
            AccuracyBonus = model.Rarity,
            MasteryRank = rank,
            RequiresAmmunition = RequiresAmmunition(data) || attack.RequiresAmmunition,
            RequiredRegions = attack.RequiredRegions ?? [],
            Source = model.Source,
            Version = model.Version,
            Type = materialized ? DamageType.Radiant : attack.Type,
            Recovery = materialized ? RecoveryOrigin.Divine : attack.Recovery
        }, model);
    }
}
