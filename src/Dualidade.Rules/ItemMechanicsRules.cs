using Dualidade.Domain;

namespace Dualidade.Rules;

// O que o modelo acrescenta à defesa do conjunto vestido. Tudo zero quando nenhum modelo traz o bloco de regras.
public readonly record struct EquipmentDefense(decimal Passive = 0, decimal Block = 0, decimal Parry = 0, ArmorKind? Armor = null);

public static class ItemMechanicsRules
{
    // Dano de arma e mitigação de armadura usam a mesma escala: comum, incomum, raro, épico, lendário.
    private static readonly decimal[] RarityShares = [0, .05m, .10m, .20m, .35m];
    private const decimal UnmetStrength = -3;
    private const decimal UnmetStrengthMovement = 2;
    public const decimal AdjacentMetres = 1.5m;

    public static decimal RarityShare(int rarity) => RarityShares[rarity];

    public static ArmorKind? Category(ItemModel model) => model.Defense?.Category switch
    {
        "light" => ArmorKind.Light,
        "medium" => ArmorKind.Medium,
        "heavy" => ArmorKind.Heavy,
        _ => null
    };

    internal static bool Valid(UnarmedRule rule) => rule.Accuracy is >= 0 and <= 20 && rule.ReturnReduction is >= 0 and <= 1
        && (rule.Dice is null || rule.Dice.Length == 1 && rule.Dice.All(d => d is not null && d.Count is > 0 and <= 20 && d.Sides is > 0 and <= 100))
        && (rule.Forms is null || rule.Forms.Length > 0 && rule.Forms.All(Enum.IsDefined) && rule.Forms.Distinct().Count() == rule.Forms.Length);
    public static bool Valid(ItemModel model)
    {
        if (model.Mechanics is not { } m) return true;
        var weapon = model.Kind == ItemKind.Weapon && model.Weapon is not null;
        var armor = model.Kind == ItemKind.Armor && model.Defense is not null;
        var shield = model.Kind == ItemKind.Shield && model.Defense is not null;
        // Arma de vestir não tem ataque próprio: só leva a regra do golpe desarmado.
        if (m.Unarmed is { } unarmed) return model is { Kind: ItemKind.Weapon, Weapon: null } && m == new ItemMechanics(Unarmed: unarmed) && Valid(unarmed);
        if (model.Kind == ItemKind.Consumable) return m.Blast is { } thrown && m == new ItemMechanics(Blast: thrown) && BlastRules.Valid(thrown) && !thrown.WeaponDamage;
        return (weapon || armor || shield || model.Kind == ItemKind.Ammunition)
            && (m.Round is null || model.Kind == ItemKind.Ammunition && Enum.IsDefined(m.Round.Value)) && (!m.Split || weapon && m.Blast is null) && (m.Blast is null || weapon && BlastRules.Valid(m.Blast))
            && m.BaseStrength is not <= 0 && m.MovementPenalty >= 0 && m.ArmorPenetration is >= 0 and <= 1
            && m.ParryBonus >= 0 && m.ExtraDefensiveWear >= 0 && m.ProjectileBlockBonus >= 0
            && (m.Forms is not { } forms || forms.Length is > 0 and <= 4 && forms.All(Enum.IsDefined) && forms.Distinct().Count() == forms.Length)
            && (m.TwoHandedDice is not { } dice || model.Weapon?.Hands == 1 && dice.Length == 1 && dice.All(d => d is not null && d.Count > 0 && d.Sides > 0))
            && (m.Accuracy is not { } accuracy || accuracy.Length is > 0 and <= 10 && accuracy.All(r => r is not null && Enum.IsDefined(r.Condition)
                && (r.Condition == AccuracyCondition.Beyond) == r.Metres is > 0 && (r.Condition == AccuracyCondition.Beyond || r.Metres is null)
                && (r.Condition != AccuracyCondition.TwoHanded || m.TwoHandedDice is not null)
                && (r.Condition != AccuracyCondition.Aimed || model.Weapon?.Family is "bows" or "crossbows" or "firearms")))
            && (m.Maneuver is not { } maneuver || weapon && maneuver.Value is >= 0 and <= 20 && maneuver.Kinds is { Length: > 0 and <= 5 } kinds && kinds.Distinct().Count() == kinds.Length
                && kinds.All(k => k is ManeuverKind.Grapple or ManeuverKind.Trip or ManeuverKind.Push or ManeuverKind.Pull or ManeuverKind.Disarm))
            && (m.Reductions is not { } reductions || reductions.Length is > 0 and <= 5 && reductions.All(r => r is not null && r.Fraction is > 0 and <= 1
                && (r.Form is null || Enum.IsDefined(r.Form.Value))) && reductions.Select(r => r.Form).Distinct().Count() == reductions.Length)
            // Cada peça só recebe as regras da própria função. A armadura escolhe entre a fração geral antiga e as reduções por forma.
            && (weapon || m.Forms is null && m.TwoHandedDice is null && m.Accuracy is null && m.ArmorPenetration == 0 && m.ParryBonus == 0 && m.ExtraDefensiveWear == 0 && m.Magazine == 0 && m.ReloadCost is null)
            && (weapon || model.Kind == ItemKind.Ammunition || m.AmmunitionType is null) && (m.AmmunitionType is null || AssetCatalogRules.Text(m.AmmunitionType, 100))
            && m.Magazine is >= 0 and <= 1000 && m.Magazine > 0 == m.ReloadCost is CombatCost.Main or CombatCost.Bonus && (m.Magazine == 0 || m.AmmunitionType is not null)
            && (armor || m.Reductions is null) && (shield || m.ProjectileBlockBonus == 0)
            && (!armor || Category(model) is not null && model.Defense!.MitigationFraction == 0);
    }

    // Requisito usa o atributo-base, para que nenhum bônus de equipamento ajude a cumprir o próprio requisito.
    private static bool Unmet(SheetState sheet, ItemMechanics mechanics) => mechanics.BaseStrength is { } required
        && SheetRules.Derive(sheet).Value!.Single(a => a.Kind == AttributeKind.Strength).Base < required;

    private static ItemModel? Model(CampaignState state, Guid character, string? itemId, ItemKind kind)
    {
        if (itemId is null || !CombatValidation.Equipment(state, character, itemId, kind).IsSuccess) return null;
        var item = state.Assets!.Items!.Single(i => i.Id == itemId);
        return state.Assets.Catalog!.Items!.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
    }

    public static Result<CombatAttack> Bind(SheetState sheet, CombatAttack attack, ItemModel model)
    {
        // Os números vêm do modelo. O que o pedido trouxer nesses campos é descartado.
        attack = attack with { Round = null, DamageBonus = 0, ArmorPenetration = 0, AccuracyRules = null, ExtraDefensiveWear = 0 };
        if (model.Mechanics is not { } m)
            return attack.TwoHanded ? Result<CombatAttack>.Fail("weapon_profile_requires_arbitration") : Result<CombatAttack>.Success(attack with { Form = null });
        if (attack.TwoHanded && m.TwoHandedDice is null || attack.Form is { } form && m.Forms?.Contains(form) != true)
            return Result<CombatAttack>.Fail("weapon_profile_requires_arbitration");
        var rank = Math.Min(CombatMath.Mastery(sheet, model.Weapon!.Family), 3);
        return Result<CombatAttack>.Success(attack with
        {
            Dice = attack.TwoHanded ? m.TwoHandedDice!.Select(d => d with { Count = checked(d.Count + rank) }).ToArray() : attack.Dice,
            AccuracyBonus = attack.AccuracyBonus + (Unmet(sheet, m) ? UnmetStrength : 0)
                + (m.Accuracy ?? []).Where(r => r.Condition == AccuracyCondition.Always || r.Condition == AccuracyCondition.TwoHanded && attack.TwoHanded).Sum(r => r.Value),
            AccuracyRules = (m.Accuracy ?? []).Where(r => r.Condition is not (AccuracyCondition.Always or AccuracyCondition.TwoHanded)).ToArray() is { Length: > 0 } rules ? rules : null,
            // A primeira forma do modelo vale quando ninguém escolheu outra.
            Form = attack.Form ?? m.Forms?[0],
            DamageBonus = RarityShare(model.Rarity),
            ArmorPenetration = m.ArmorPenetration,
            ExtraDefensiveWear = m.ExtraDefensiveWear
        });
    }

    internal static bool Unarmed(CombatAttack attack) => attack is { WeaponId: null, ImplantId: null, Strahl: null, MasteryId: "martial-arts", Melee: true, Dice.Length: > 0 };
    public static Result<bool> ValidGear(CampaignState state, Guid character, CombatAttack attack) => attack.GearId is null ? Result<bool>.Success(true)
        : Unarmed(attack) && Model(state, character, attack.GearId, ItemKind.Weapon)?.Mechanics?.Unarmed is { } rule && (attack.Form is not { } form || rule.Forms?.Contains(form) != false)
            ? Result<bool>.Success(true) : Result<bool>.Fail("combat_gear_incompatible");
    // Forma que só existe por causa da peça fica marcada. O golpe que a pessoa declarou não diz qual seria a dele, então volta a não ter forma.
    internal static bool GivesForm(CampaignState state, Guid character, CombatAttack attack) =>
        attack is { GearId: not null, Form: not null } && Model(state, character, attack.GearId, ItemKind.Weapon)?.Mechanics?.Unarmed?.Forms is not null;
    // Lido na hora do golpe: peça quebrada ou guardada deixa de ajudar, e o soco continua sendo o soco.
    public static CombatAttack Geared(CampaignState state, Guid character, CombatAttack attack)
    {
        if (attack.GearId is null || !Unarmed(attack)) return attack;
        // A peça pode ser vestida ou implantada; a conta é a mesma.
        var (rule, rarity) = CyberneticsCombat.Claw(state, character, attack.GearId) is { } claw ? claw : Model(state, character, attack.GearId, ItemKind.Weapon) is { Mechanics.Unarmed: { } worn } model ? (worn, model.Rarity) : (null, 0);
        return rule is null ? attack.GearForm ? attack with { Form = attack.BareForm } : attack : attack with
        {
            Dice = [.. attack.Dice, .. rule.Dice ?? []],
            AccuracyBonus = attack.AccuracyBonus + rule.Accuracy + rarity,
            DamageBonus = attack.DamageBonus + RarityShare(rarity),
            Form = attack.Form ?? rule.Forms?[0]
        };
    }

    // Arma com tipo de munição declarado recusa pilha de outro tipo. Com carregador, só a carga da própria arma dispara.
    public static bool Feeds(AssetState assets, ItemModel weapon, string? ammunitionId)
    {
        if (weapon.Mechanics?.AmmunitionType is not { } type) return true;
        if (ammunitionId is null) return weapon.Mechanics.Magazine > 0;
        return weapon.Mechanics.Magazine == 0 && (assets.Items ?? []).FirstOrDefault(i => i.Id == ammunitionId) is { } stack && Model(assets, stack)?.Mechanics?.AmmunitionType == type;
    }
    // A munição da pilha, ou a que está no carregador.
    public static CombatAttack Chamber(CampaignState state, CombatAttack attack)
    {
        if (!attack.RequiresAmmunition || state.Assets is not { } assets) return attack; var held = (assets.Items ?? []).FirstOrDefault(i => i.Id == (attack.AmmunitionItemId ?? attack.WeaponId)); if (held is null) return attack;
        var round = attack.AmmunitionItemId is not null ? Model(assets, held)?.Mechanics?.Round : held.Loaded is { } pin ? (assets.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == pin.Id && m.Version == pin.Version)?.Mechanics?.Round : null;
        return round switch
        {
            null => attack,
            AmmunitionEffect.Piercing => attack with { Round = round, ArmorPenetration = 1 - (1 - attack.ArmorPenetration) * (1 - RoundPenetration) },
            AmmunitionEffect.Blunt => attack with { Round = round, Form = PhysicalForm.Blunt },
            _ => attack with { Round = round }
        };
    }
    public const decimal RoundPenetration = .1m;
    private static ItemModel? Model(AssetState assets, ItemInstance item) => (assets.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
    public static CombatCost? ReloadCost(AssetState? assets, SheetState sheet, string? weaponId) =>
        (assets?.Items ?? []).FirstOrDefault(i => i.Id == weaponId) is { } item && Model(assets!, item) is { Weapon: { } weapon, Mechanics.ReloadCost: { } cost }
            ? ConventionalMasteryRules.FreeReload(sheet, weapon.Family) ? CombatCost.Free : cost : null;
    // Completa o carregador até o limite com o que a pilha tiver. Carregador cheio ou pilha vazia não gastam nada.
    public static Result<ItemInstance[]> Reload(AssetState assets, string? weaponId, string? ammunitionId, string reason)
    {
        var weapon = (assets.Items ?? []).FirstOrDefault(i => i.Id == weaponId); var stack = (assets.Items ?? []).FirstOrDefault(i => i.Id == ammunitionId);
        if (weapon is null || stack is null || Model(assets, weapon) is not { Mechanics: { Magazine: > 0 } rules } || weapon.OwnerCharacterId != stack.OwnerCharacterId
            || InventoryRules.EffectiveIntegrity(weapon) is not > 0 || InventoryRules.IsDestroyed(stack) || Model(assets, stack) is not { Kind: ItemKind.Ammunition } ammo || ammo.Mechanics?.AmmunitionType != rules.AmmunitionType)
            return Result<ItemInstance[]>.Fail("combat_ammunition_unavailable");
        // Um carregador, uma munição: misturar tiraria de quem atira a escolha do próximo disparo.
        var loaded = ammo.Mechanics!.Round is null ? null : new DefinitionPin(ammo.Id, ammo.Version); if (weapon.Ammunition > 0 && weapon.Loaded != loaded) return Result<ItemInstance[]>.Fail("weapon_loaded_with_other");
        var amount = Math.Min(rules.Magazine - weapon.Ammunition, stack.Quantity);
        if (amount <= 0) return Result<ItemInstance[]>.Fail(stack.Quantity <= 0 ? "combat_ammunition_unavailable" : "weapon_already_loaded");
        return Result<ItemInstance[]>.Success(assets.Items!.Select(i => i.Id == weapon.Id ? i with { Ammunition = i.Ammunition + amount, Loaded = loaded, History = [.. i.History ?? [], reason] }
            : i.Id == stack.Id ? i with { Quantity = i.Quantity - amount, History = [.. i.History ?? [], reason] } : i).ToArray());
    }

    public static decimal Accuracy(CombatAttack attack, decimal distance, DefenseChoice defense, bool opportunity, bool moved = false, bool first = false, bool aimed = false) => (attack.AccuracyRules ?? [])
        .Where(r => r.Condition switch
        {
            AccuracyCondition.Adjacent => distance <= AdjacentMetres,
            AccuracyCondition.Beyond => distance > r.Metres,
            AccuracyCondition.FarHalf => distance > attack.ReachMetres / 2,
            AccuracyCondition.Opportunity => opportunity,
            AccuracyCondition.AgainstParry => defense == DefenseChoice.Parry,
            AccuracyCondition.AfterMove => moved,
            AccuracyCondition.FirstAfterMove => moved && first,
            AccuracyCondition.Aimed => aimed,
            _ => false
        }).Sum(r => r.Value);

    // Metade do deslocamento de um movimento normal, já com carga, condição e armadura.
    public static bool Moved(CampaignState state, Encounter e, Guid actor) => e.Turn is { } turn && turn.CharacterId == actor
        && CombatMovement.Maximum(state, e, actor) is > 0 and var maximum && turn.MovementSpent >= maximum / 2;
    public static bool FavorsFirst(CombatProfile profile) => profile.Attacks.Any(a => a.AccuracyRules?.Any(r => r.Condition == AccuracyCondition.FirstAfterMove) == true);

    // A melhor arma na mão para esta manobra. Duas armas que ajudam não somam. Sem nenhuma, valem os 2 m de sempre.
    public static (decimal Bonus, decimal Reach) Maneuver(CampaignState state, CombatProfile profile, ManeuverKind kind)
    {
        var (bonus, reach) = (0m, 2m);
        foreach (var id in profile.Attacks.Select(a => a.WeaponId).OfType<string>().Distinct())
            if (Model(state, profile.CharacterId, id, ItemKind.Weapon) is { Mechanics.Maneuver: { } rule, Weapon: { } weapon } && rule.Kinds.Contains(kind))
                (bonus, reach) = (Math.Max(bonus, rule.Value), Math.Max(reach, weapon.ReachMetres));
        return (bonus, reach);
    }

    public static MitigationPolicy? Armor(ItemModel model, string id, decimal penetration = 0)
    {
        if (model.Mechanics is null) return model.Defense is { } legacy ? new(id, model.Source, legacy.MitigationFraction) : null;
        if (model.Mechanics.Reductions is not { } reductions) return null;
        var scale = (1 + RarityShare(model.Rarity)) * (1 - penetration);
        return new(id, model.Source, Type: DamageType.Physical, ByForm: [.. reductions.Select(r => r with { Fraction = Math.Min(1, r.Fraction * scale) })]);
    }

    // Para comparar armaduras sem saber quem ataca: a média das quatro formas, com o mesmo peso para cada uma.
    public static decimal TypicalReduction(ItemModel model) => Armor(model, "typical") is { ByForm: { } lines }
        ? Enum.GetValues<PhysicalForm>().Average(form => (lines.FirstOrDefault(r => r.Form == form) ?? lines.FirstOrDefault(r => r.Form is null))?.Fraction ?? 0)
        : model.Defense?.MitigationFraction ?? 0;

    public static MitigationPolicy? Armor(CampaignState state, Guid character, string? armorId, decimal penetration = 0) =>
        Model(state, character, armorId, ItemKind.Armor) is { } model ? Armor(model, "armor:" + armorId, penetration) : null;

    public static EquipmentDefense Defense(CampaignState state, SheetState sheet, CombatProfile profile, PhysicalForm? incoming = null)
    {
        decimal passive = 0, block = 0, parry = 0; ArmorKind? kind = null;
        if (Model(state, profile.CharacterId, profile.ArmorId, ItemKind.Armor) is { Mechanics: { } worn } armor)
        {
            kind = Category(armor);
            if (Unmet(sheet, worn)) passive += UnmetStrength;
        }
        if (Model(state, profile.CharacterId, profile.ShieldId, ItemKind.Shield) is { Mechanics: { } held, Defense: { } data })
        {
            passive += data.PassiveBonus;
            block += data.BlockBonus + (Unmet(sheet, held) ? UnmetStrength : 0) + (incoming == PhysicalForm.Projectile ? held.ProjectileBlockBonus : 0);
            parry += data.ParryBonus;
        }
        // O Aparo responde com o contra-ataque declarado; a arma dele é a que está aparando.
        if (profile.CounterAttackId is { } counter && profile.Attacks.FirstOrDefault(a => a.Id == counter)?.WeaponId is { } weapon)
            parry += Model(state, profile.CharacterId, weapon, ItemKind.Weapon)?.Mechanics?.ParryBonus ?? 0;
        return new(passive, block, parry, kind);
    }

    // Primeiro os metros perdidos, depois a metade da armadura pesada demais para quem veste.
    public static decimal Movement(CampaignState state, SheetState sheet, CombatProfile profile, decimal amount)
    {
        var armor = Model(state, profile.CharacterId, profile.ArmorId, ItemKind.Armor)?.Mechanics;
        var shield = Model(state, profile.CharacterId, profile.ShieldId, ItemKind.Shield)?.Mechanics;
        var lost = Math.Max(0, (armor?.MovementPenalty ?? 0) - PerkRules.PenaltyRelief(state, profile, profile.ArmorId)) + Math.Max(0, (shield?.MovementPenalty ?? 0) - PerkRules.PenaltyRelief(state, profile, profile.ShieldId)) + (shield is not null && Unmet(sheet, shield) ? UnmetStrengthMovement : 0);
        if (profile.Attacks.Where(a => a.WeaponId is not null).Select(a => a.WeaponId).Distinct()
            .Any(id => Model(state, profile.CharacterId, id, ItemKind.Weapon)?.Mechanics is { } weapon && Unmet(sheet, weapon))) lost += UnmetStrengthMovement;
        if (lost == 0 && armor?.BaseStrength is null) return amount;
        return Math.Max(0, amount - lost) * (armor is not null && Unmet(sheet, armor) ? .5m : 1);
    }
}
