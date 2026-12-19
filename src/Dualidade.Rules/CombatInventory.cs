using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatInventory
{
    public static CombatCost Cost(ItemInstance item, CombatChange c, TurnState turn) => c.Consume ? CombatCost.Main
        : c.ItemPosition == "chão" && item.Position != "mochila" ? CombatCost.Free
        : item.Position == "mochila" || !turn.FreeInteractionAvailable ? CombatCost.Bonus : CombatCost.Free;
    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        var item = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == c.ItemId && i.OwnerCharacterId == c.ActorId);
        if (item is null || InventoryRules.EffectiveIntegrity(item) is not > 0 || item.Quantity <= 0) return Result<bool>.Fail("combat_equipment_unavailable");
        var model = state.Assets!.Catalog!.Items!.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
        if (!InventoryRules.CanStack(model.Kind) && item.Quantity != 1) return Result<bool>.Fail("equipment_stack_requires_separation");
        if (model.Kind == ItemKind.Armor) return Result<bool>.Fail("armor_change_requires_narrative_resolution");
        if (c.Consume && !InventoryRules.CanStack(model.Kind) || !c.Consume && !new[] { "mão", "mochila", "cinto", "chão" }.Contains(c.ItemPosition)) return Result<bool>.Fail("invalid_combat_interaction");
        return CombatValidation.Cost(e.Turn!, CombatValidation.Participant(state, e, c.ActorId!.Value), Cost(item, c, e.Turn!));
    }
    public static void Apply(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.State, s.Encounter, c)); var item = s.State.Assets!.Items!.Single(i => i.Id == c.ItemId); var cost = Cost(item, c, s.Encounter.Turn!);
        s.Spend(cost);
        if (cost == CombatCost.Free && c.ItemPosition != "chão") s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { FreeInteractionAvailable = false } };
        s.ApplyAsset(c.Consume ? new(AssetAction.ConsumeItem, Id: item.Id, Quantity: 1, Reason: "Consumo confirmado em combate")
            : new(AssetAction.MoveItem, Id: item.Id, Position: c.ItemPosition, Slot: c.ItemSlot, Reason: "Interação confirmada em combate"));
        s.Event("item_interaction", c.ActorId, message: c.Consume ? "Uma unidade consumida; efeitos específicos exigem definição aprovada." : "Item movimentado com custo de interação.");
    }
}
