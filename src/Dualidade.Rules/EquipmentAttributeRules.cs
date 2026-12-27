using Dualidade.Domain;

namespace Dualidade.Rules;

// Bônus de atributo por raridade: raro, épico e lendário somam uma parte da base, cada peça com o próprio teto. O atributo é do modelo, nunca escolhido na hora.
public static class EquipmentAttributeRules
{
    public const string ModifierPrefix = "equip:";
    private static readonly (decimal Share, decimal Cap)[] ByRarity = [(0, 0), (0, 0), (.05m, 25), (.10m, 75), (.15m, 150)];

    public static bool Valid(ItemModel model) => model.Attribute is not { } grant || Enum.IsDefined(grant.Kind)
        // CON mudaria o HP máximo no meio de um saque ou de uma quebra. Fica recusada até a regra dizer o que acontece com o HP atual.
        && grant.Kind != AttributeKind.Constitution
        && model.Kind is ItemKind.Weapon or ItemKind.Shield or ItemKind.Armor or ItemKind.Accessory && model.Rarity is >= 2 and <= 4
        && grant.Limit is >= 1 and <= 20 && (grant.Place is null ? grant.Limit == 1 : AssetCatalogRules.Text(grant.Place, 100) && (model.Kind == ItemKind.Accessory || model is { Kind: ItemKind.Weapon, Weapon: null }));

    public static decimal Bonus(int rarity, decimal attribute) => Math.Min(ByRarity[rarity].Cap, attribute * ByRarity[rarity].Share);
    public static string Describe(int rarity) => $"+{ByRarity[rarity].Share * 100:0}%, até {ByRarity[rarity].Cap:0}";

    // Refeito a cada comando a partir do inventário. A base nunca é tocada, então o bônus não ajuda ninguém a cumprir o requisito da própria peça.
    public static SheetState Apply(CampaignState state, Guid character, SheetState sheet)
    {
        var plain = sheet.Modifiers.Where(m => !m.Id.StartsWith(ModifierPrefix, StringComparison.Ordinal)).ToArray();
        var worn = Worn(state, character);
        if (worn.Length == 0) return plain.Length == sheet.Modifiers.Length ? sheet : sheet with { Modifiers = plain };
        if (SheetRules.Derive(sheet with { Modifiers = plain }) is not { IsSuccess: true, Value: { } derived }) return sheet;
        AttributeModifier[] next = [.. plain, .. worn.GroupBy(m => m.Attribute!.Kind).OrderBy(g => g.Key)
            .Select(g => (g.Key, Total: decimal.Truncate(g.Sum(m => Bonus(m.Rarity, derived.Single(a => a.Kind == g.Key).Base))))).Where(g => g.Total > 0)
            .Select(g => new AttributeModifier(ModifierPrefix + g.Key, g.Key, ModifierLayer.Temporary, ModifierOperation.Add, g.Total))];
        return next.SequenceEqual(sheet.Modifiers) ? sheet : sheet with { Modifiers = next };
    }
    public static CampaignState Settle(CampaignState state)
    {
        if (state.Assets?.Catalog?.Items?.Any(m => m.Attribute is not null) != true) return state;
        var characters = state.Characters.Select(c => c.Sheet is null || Apply(state, c.Id, c.Sheet) is var sheet && ReferenceEquals(sheet, c.Sheet) ? c : c with { Sheet = sheet }).ToList();
        return characters.SequenceEqual(state.Characters) ? state : state with { Characters = characters };
    }

    // Vestida, ou na mão, e inteira. Luva e greva são arma de vestir: têm lugar no corpo e não ocupam a mão.
    // Duas mãos seguram duas peças de uma mão ou uma de duas; só uma armadura; adorno respeita o lugar do corpo.
    private static ItemModel[] Worn(CampaignState state, Guid character)
    {
        var pieces = (state.Assets?.Items ?? []).Where(i => i.OwnerCharacterId == character && i.Quantity == 1 && InventoryRules.EffectiveIntegrity(i) is > 0)
            .Select(i => (Item: i, Model: state.Assets!.Catalog?.Items?.FirstOrDefault(m => m.Id == i.ModelId && m.Version == i.ModelVersion && m.Verified)))
            .Where(p => p.Model is not null && (p.Model.Kind is ItemKind.Weapon or ItemKind.Shield ? p.Item.Position is "mão" or "equipado" : p.Item.Position is not ("mochila" or "cinto" or "chão" or "ground")))
            .Select(p => p.Model!).OrderByDescending(m => m.Attribute is null ? 0 : m.Rarity).ThenBy(m => m.Id, StringComparer.Ordinal).ToArray();
        var hands = 2; var worn = new List<ItemModel>();
        foreach (var held in pieces.Where(m => m.Kind is ItemKind.Weapon or ItemKind.Shield && m.Attribute?.Place is null))
        {
            var needed = held.Weapon?.Hands ?? 1; if (needed > hands) continue;
            hands -= needed; worn.Add(held);
        }
        worn.AddRange(pieces.Where(m => m.Kind == ItemKind.Armor).Take(1));
        worn.AddRange(pieces.Where(m => m.Attribute is { Place: not null } || m is { Kind: ItemKind.Accessory, Attribute: not null }).GroupBy(m => m.Attribute!.Place ?? m.Id, StringComparer.Ordinal).SelectMany(g => g.Take(g.Min(m => m.Attribute!.Limit))));
        return [.. worn.Where(m => m.Attribute is not null)];
    }
}
