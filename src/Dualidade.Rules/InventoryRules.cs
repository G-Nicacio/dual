using Dualidade.Domain;

namespace Dualidade.Rules;

public static class InventoryRules
{
    public static bool CanStack(ItemKind kind) => kind is ItemKind.Consumable or ItemKind.Ammunition;
    public static decimal? EffectiveIntegrity(ItemInstance item)
    {
        var effective = PropertyRules.Integrity(item.Integrity, item.Overlays);
        // Legado sem marcador: zero de base ocultado por apagamento não autoriza ressuscitar a cópia.
        return item.Destroyed == true || item.Destroyed is null && item.Integrity <= 0 && effective is null ? 0 : effective;
    }
    public static bool IsDestroyed(ItemInstance item) => EffectiveIntegrity(item) == 0;
    public static bool CarriesWeight(ItemInstance item) => item.Quantity > 0 && !IsDestroyed(item) && item.Position is not ("chão" or "ground");
    public static ItemInstance WithOverlays(ItemInstance item, PhysicalPropertyOverlay[] overlays)
    {
        var next = item with { Overlays = overlays, Destroyed = IsDestroyed(item) };
        return next with { Destroyed = next.Destroyed == true || EffectiveIntegrity(next) == 0 };
    }
    public static Result<decimal> TotalWeight(ItemInstance[] items)
    {
        try { return Result<decimal>.Success(items.Where(CarriesWeight).Sum(i => checked((PropertyRules.ItemWeight(i) ?? 0) * i.Quantity))); }
        catch (OverflowException) { return Result<decimal>.Fail("numeric_overflow"); }
    }
    public static LoadView Load(Guid characterId, SheetState sheet, ItemInstance[] items)
    {
        var inventory = items.Where(i => i.OwnerCharacterId == characterId && CarriesWeight(i)).ToArray();
        var total = TotalWeight(inventory); var incomplete = inventory.Any(i => PropertyRules.ItemWeight(i) is null) || !total.IsSuccess;
        var strength = SheetRules.Derive(sheet).Value!.Single(v => v.Kind == AttributeKind.Strength);
        try
        {
            var comfortable = checked(strength.Effective * 2); var transport = checked(strength.Effective * 5); var lift = checked(strength.Effective * 10);
            return new(characterId, incomplete ? null : total.Value, comfortable, transport, lift, incomplete,
                !strength.Available ? "FOR indisponível: transporte convencional exige arbitragem" : incomplete ? "Peso incompleto (P03)" : total.Value > transport ? "Não transportável convencionalmente" : total.Value > comfortable ? "Meio movimento" : "Confortável");
        }
        catch (OverflowException) { return new(characterId, incomplete ? null : total.Value, null, null, null, true, "Carga fora da precisão numérica; exige arbitragem"); }
    }
}
