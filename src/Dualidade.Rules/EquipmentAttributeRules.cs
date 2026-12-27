using Dualidade.Domain;

namespace Dualidade.Rules;

// Bônus de atributo por raridade: raro, épico e lendário somam uma parte da base, cada peça com o próprio teto. O atributo é do modelo, nunca escolhido na hora.
public static class EquipmentAttributeRules
{
    public const string ModifierPrefix = "equip:";
    private static readonly (decimal Share, decimal Cap)[] ByRarity = [(0, 0), (0, 0), (.05m, 25), (.10m, 75), (.15m, 150)];

    public static bool Valid(ItemModel model) => model.Attribute is not { } grant || Enum.IsDefined(grant.Kind)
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

    private static readonly string[] Arms = ["arm", "hand", "braço", "braco", "mão", "mao"], Legs = ["leg", "foot", "perna", "pé"];
    // Quem perdeu um braço usa metade dos anéis, e um par vira uma peça só; sem nenhum, o lugar deixa de existir.
    private static int Room(string place, int limit, int arms, int legs)
    {
        bool On(params string[] names) => names.Any(n => place.StartsWith(n, StringComparison.OrdinalIgnoreCase));
        var left = On("mão", "mãos", "dedo", "pulso", "antebraço", "braço") ? arms : On("pé", "perna", "tornozelo") ? legs : 2;
        return (limit * left + 1) / 2;
    }
    private static bool At(ItemInstance item, params string[] places) => places.Contains(item.Position.Trim(), StringComparer.OrdinalIgnoreCase);
    // Vestida, ou na mão, e inteira, pelo lugar que o inventário registra. Lugar que a mesa inventou não conta: guardar numa bainha não é vestir.
    // Luva e greva são arma de vestir: têm lugar no corpo e não ocupam a mão. Duas mãos seguram duas peças de uma mão ou uma de duas.
    // Passou do que cabe, vale a ordem do inventário. Raridade nunca decide o que a pessoa está usando.
    private static ItemModel[] Worn(CampaignState state, Guid character)
    {
        var fighter = (state.Encounters ?? []).FirstOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == character))?.Participants.First(p => p.Profile.CharacterId == character);
        var sheet = state.Characters.FirstOrDefault(c => c.Id == character)?.Sheet; if (fighter is not null && sheet is not null) fighter = TrwanieRules.Effective(sheet, fighter);
        var injuries = sheet?.Resources?.Health?.Injuries ?? [];
        // Em combate a anatomia do encontro manda; fora dele, a lesão registrada. Membro reconstruído volta a valer.
        string[] lost = fighter?.Anatomy is { Length: > 0 } anatomy ? [.. anatomy.Where(r => r is { Functional: false, Severity: >= 3 }).Select(r => r.Id)]
            : [.. injuries.Where(i => i.Condition == "destruída" && i.Regeneration?.Reconstructed != true).Select(i => i.Region)];
        string[] idle = fighter?.Anatomy is { Length: > 0 } body ? [.. body.Where(r => !r.Functional).Select(r => r.Id)] : lost;
        static int Pair(string[] regions, string[] names) => Math.Max(0, 2 - regions.Count(r => names.Any(n => r.Contains(n, StringComparison.OrdinalIgnoreCase))));
        var hands = Pair(idle, Arms); var arms = Pair(lost, Arms); var legs = Pair(lost, Legs);
        var pieces = (state.Assets?.Items ?? []).Where(i => i.OwnerCharacterId == character && i.Quantity == 1 && InventoryRules.EffectiveIntegrity(i) is > 0)
            .Select(i => (Item: i, Model: state.Assets!.Catalog?.Items?.FirstOrDefault(m => m.Id == i.ModelId && m.Version == i.ModelVersion && m.Verified)!)).Where(p => p.Model is not null).ToArray();
        var worn = new List<ItemModel>();
        foreach (var (item, held) in pieces.Where(p => p.Model.Kind is ItemKind.Weapon or ItemKind.Shield && p.Model.Attribute?.Place is null && At(p.Item, "mão", "mãos", "equipado", "equipada")))
        {
            var needed = held.Weapon?.Hands ?? 1; if (needed > hands) continue;
            hands -= needed; worn.Add(held);
        }
        var dressed = pieces.Where(p => At(p.Item, "equipado", "equipada", "vestido", "vestida")).ToArray();
        // No encontro, a armadura é a que o perfil de combate declarou.
        worn.AddRange(dressed.Where(p => p.Model.Kind == ItemKind.Armor && (fighter is null || p.Item.Id == fighter.Profile.ArmorId)).Select(p => p.Model).Take(1));
        worn.AddRange(dressed.Select(p => p.Model).Where(m => m.Attribute is { Place: not null } || m is { Kind: ItemKind.Accessory, Attribute: not null })
            .GroupBy(m => m.Attribute!.Place ?? m.Id, StringComparer.Ordinal).SelectMany(g => g.Take(Room(g.Key, g.Min(m => m.Attribute!.Limit), arms, legs))));
        return [.. worn.Where(m => m.Attribute is not null)];
    }
}
