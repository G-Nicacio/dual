using Dualidade.Domain;

namespace Dualidade.Rules;

// Integridade convencional de uma cópia de equipamento escolhida na ativação.
// Sem Relíquias, pilhas, overlays, ataque ou geometria especial neste recorte.
internal static class VoxIntegrityRules
{
    internal sealed record Candidate(CampaignState State, VoxIntegrityReceipt Receipt);

    internal static bool ValidDiceEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Integrity
        && effect.VoxDice is { Count: >= 1 and <= 100, Sides: >= 2 and <= 1000 }
        && effect.VoxIntegrityRepair is not null && effect.Amount is null && effect.OnResult == "always"
        && effect.ReferenceId is null && effect.DamageKind is null
        && effect.Restrictions == HealingRestriction.None && effect.HealingMethod == HealingMethod.Cure
        && effect.PropertyAction is null && effect.PropertyValue is null && effect.VoxDamageType is null;

    internal static bool Supported(ManifestationDefinition d) => d.Effects is { Length: 1 } && ValidDiceEffect(d.Effects[0])
        && string.IsNullOrWhiteSpace(d.Activation.Trigger) && d.Targeting.Resolution == ResolutionKind.Manual
        && string.IsNullOrWhiteSpace(d.Targeting.Area) && d.Targeting.RangeMetres is null
        && !d.Targeting.LineOfSight && !d.Targeting.LineOfEffect && d.Targeting.Attribute is null
        && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense);

    internal static Result<ItemInstance> ValidateTarget(CampaignState state, Guid[] targets, string? itemId)
    {
        if (!AssetCatalogRules.Text(itemId, 100)) return Result<ItemInstance>.Fail("vox_integrity_item_unavailable");
        var item = (state.Assets?.Items ?? []).SingleOrDefault(i => i.Id == itemId);
        if (item is null || targets.Length != 1 || targets[0] != item.OwnerCharacterId || item.Quantity != 1
            || !state.Characters.Any(c => c.Id == item.OwnerCharacterId))
            return Result<ItemInstance>.Fail("vox_integrity_item_unavailable");
        var model = (state.Assets?.Catalog?.Items ?? []).SingleOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion && m.Verified);
        if (model is null || InventoryRules.CanStack(model.Kind) || (item.Overlays ?? []).Length != 0
            || InventoryRules.IsDestroyed(item) || item.Integrity <= 0 || item.Integrity > model.MaximumIntegrity)
            return Result<ItemInstance>.Fail("vox_integrity_item_unavailable");
        return Result<ItemInstance>.Success(item);
    }

    internal static Result<Candidate> Resolve(CampaignState state, Guid commandId, ManifestationInstance instance,
        StructuredEffect effect, AssetChange change)
    {
        if (!ValidDiceEffect(effect) || effect.VoxDice is not { } dice || effect.VoxIntegrityRepair is not { } repair
            || instance.VoxIntegrity is not { } cast || change.VoxRolls is not { } rolls
            || rolls.Length != dice.Count + cast.ExtraDice || rolls.Any(r => r < 1 || r > dice.Sides)
            || !change.ManualAcknowledgement || change != new AssetChange(AssetAction.ApplyManifestationEffect,
                Id: change.Id, Reason: change.Reason, EffectOrder: effect.Order, ManualAcknowledgement: true, VoxRolls: rolls))
            return Result<Candidate>.Fail("invalid_vox_integrity_resolution");
        if (state.Table?.Paused == true || !TableRules.SafeBoundary(state, instance.Id)
            || !(state.Assets?.Scopes ?? []).Any(scope => scope.Id == instance.ActivationTrace?.ScopeId && scope.End is null))
            return Result<Candidate>.Fail("vox_integrity_window_closed");
        var eligible = ValidateTarget(state, instance.Targets, instance.Parameters);
        if (!eligible.IsSuccess) return Result<Candidate>.Fail(eligible.Error!);
        var item = eligible.Value!;
        var magnitude = checked(rolls.Sum() * cast.Intelligence / 100m * cast.MagnitudeMultiplier);
        var applied = AssetEngine.Apply(state, commandId, new(repair ? AssetAction.RepairItem : AssetAction.WearItem,
            Id: item.Id, Amount: magnitude, Reason: change.Reason));
        if (!applied.IsSuccess) return Result<Candidate>.Fail(applied.Error!);
        var next = applied.Value!;
        var after = next.Assets!.Items!.Single(i => i.Id == item.Id).Integrity;
        return Result<Candidate>.Success(new(next, new(effect.Order, item.Id, item.OwnerCharacterId, repair,
            rolls.ToArray(), magnitude, item.Integrity, after)));
    }
}
