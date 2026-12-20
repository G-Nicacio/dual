using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatEquipmentRules
{
    public static RacialMaterialization? MaterializedSource(CampaignState state, CombatAttack attack) =>
        attack.AmmunitionItemId is { } ammo ? RacialCapabilityRules.Materialized(state, ammo) ?? (attack.WeaponId is { } weapon ? RacialCapabilityRules.Materialized(state, weapon) : null)
            : attack.WeaponId is { } fallbackWeapon ? RacialCapabilityRules.Materialized(state, fallbackWeapon) : null;
    public static Result<CombatAttack> BindWeapon(CampaignState state, Guid actor, CombatAttack attack)
    {
        var usable = CombatValidation.Equipment(state, actor, attack.WeaponId, ItemKind.Weapon);
        if (!usable.IsSuccess) return Result<CombatAttack>.Fail(usable.Error!);
        var item = state.Assets!.Items!.Single(i => i.Id == attack.WeaponId);
        var model = state.Assets.Catalog!.Items!.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
        if (model.Weapon is not { } data || !data.AllowedAttributes.Contains(attack.Attribute) || data.Dice.Length != 1)
            return Result<CombatAttack>.Fail("weapon_profile_requires_arbitration");
        var rank = CombatMath.Mastery(CombatValidation.Sheet(state, actor), data.Family);
        var materialized = MaterializedSource(state, attack) is not null;
        return Result<CombatAttack>.Success(attack with
        {
            Dice = data.Dice.Select(d => d with { Count = checked(d.Count + Math.Min(rank, 3)) }).ToArray(),
            FixedDamage = [],
            MasteryId = data.Family,
            ReachMetres = data.ReachMetres,
            AccuracyBonus = model.Rarity,
            MasteryRank = rank,
            RequiresAmmunition = data.Family is "bows" or "crossbows" or "firearms" || attack.RequiresAmmunition,
            RequiredRegions = attack.RequiredRegions ?? [],
            Source = model.Source,
            Version = model.Version,
            Type = materialized ? DamageType.Radiant : attack.Type,
            Recovery = materialized ? RecoveryOrigin.Divine : attack.Recovery
        });
    }
}
