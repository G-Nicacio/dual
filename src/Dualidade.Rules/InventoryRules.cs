using Dualidade.Domain;

namespace Dualidade.Rules;

public static class InventoryRules
{
    public static Result<decimal> TotalWeight(ItemInstance[] items)
    {
        try { return Result<decimal>.Success(items.Where(i => i.Quantity > 0 && i.Integrity > 0).Sum(i => checked((PropertyRules.ItemWeight(i) ?? 0) * i.Quantity))); }
        catch (OverflowException) { return Result<decimal>.Fail("numeric_overflow"); }
    }
    public static LoadView Load(Guid characterId, SheetState sheet, ItemInstance[] items)
    {
        var inventory = items.Where(i => i.OwnerCharacterId == characterId && i.Quantity > 0 && i.Integrity > 0).ToArray();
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
