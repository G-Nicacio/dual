using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte explícito: uma condição comum seguida de dano, alvo único, uma resistência
// compartilhada e uma confirmação atômica. Não interpreta combinações arbitrárias.
internal static class VoxCompositeRules
{
    internal static ManifestationDefinition ConditionDefinition(ManifestationDefinition d) => d with
    {
        Effects = [d.Effects[0]],
        Targeting = d.Targeting with { VoxSharedSave = false }
    };

    internal static ManifestationDefinition DamageDefinition(ManifestationDefinition d) => d with
    {
        Effects = [d.Effects[1]],
        Targeting = d.Targeting with { VoxSharedSave = false }
    };

    internal static bool Supported(ManifestationDefinition d) => d.Targeting.VoxSharedSave
        && !d.Targeting.VoxHalfDamageOnSave && d.Targeting.Resolution == ResolutionKind.Save
        && string.IsNullOrWhiteSpace(d.Targeting.Area)
        && d.Effects is { Length: 2 } && d.Effects[0] is { } condition && d.Effects[1] is { } damage
        && condition.Order < damage.Order && condition.VoxCondition is { Remove: false, BleedingGrade: null, PeriodicDamage: null }
        && VoxConditionRules.Supported(ConditionDefinition(d)) && VoxDamageRules.Supported(DamageDefinition(d));

    internal static Result<Encounter> ValidateTarget(CampaignState state, Guid casterId, Guid[] targets, ManifestationDefinition d)
    {
        var condition = VoxConditionRules.ValidateTarget(state, casterId, targets, ConditionDefinition(d));
        return condition.IsSuccess ? VoxDamageRules.ValidateTarget(state, casterId, targets, DamageDefinition(d)) : condition;
    }

    internal static Result<CampaignState> Resolve(CampaignState state, Guid commandId, ManifestationInstance instance, AssetChange change)
    {
        if (instance.VoxCondition is not { Area: false, PeriodicDamage: null } conditionCast
            || instance.VoxDamage is not { Area: false, HalfDamageOnSave: false, Resolution: ResolutionKind.Save } damageCast
            || instance.Effects is not { Length: 2 } || (instance.AppliedEffectOrders ?? []).Length != 0
            || instance.Effects[0].VoxCondition is not { Remove: false, BleedingGrade: null, PeriodicDamage: null }
            || instance.Effects[0].Order >= instance.Effects[1].Order
            || conditionCast.Attribute != damageCast.SaveAttribute || conditionCast.Difficulty != 11 + damageCast.AccuracyBonus
            || change.EffectOrder != instance.Effects[0].Order || change.VoxRolls is null)
            return Result<CampaignState>.Fail("invalid_vox_composite_resolution");
        if (!TableRules.SafeBoundary(state, instance.Id) || state.Table?.Paused == true)
            return Result<CampaignState>.Fail("vox_composite_window_closed");
        var conditionEffect = instance.Effects[0];
        var damageEffect = instance.Effects[1];
        var condition = VoxConditionRules.Resolve(state, commandId, instance, conditionEffect, change with { VoxRolls = null });
        if (!condition.IsSuccess) return Result<CampaignState>.Fail(condition.Error!);
        var first = condition.Value!;
        // O resultado da resistência é o mesmo, inclusive se o primeiro efeito alterar a ficha.
        var damage = VoxDamageRules.Resolve(first.State, instance, damageEffect,
            change with { EffectOrder = damageEffect.Order }, sharedSaveTotal: first.Receipt.Total);
        if (!damage.IsSuccess) return Result<CampaignState>.Fail(damage.Error!);
        var second = damage.Value!;
        var assets = second.State.Assets!;
        var current = assets.Instances!.Single(i => i.Id == instance.Id);
        var updated = current with
        {
            AppliedEffectOrders = [conditionEffect.Order, damageEffect.Order],
            VoxConditionResult = first.Receipt,
            VoxDamageResult = second.Receipt
        };
        return Result<CampaignState>.Success(second.State with
        {
            Assets = assets with { Instances = assets.Instances!.Select(i => i.Id == instance.Id ? updated : i).ToArray() }
        });
    }
}
