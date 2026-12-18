using Dualidade.Domain;

namespace Dualidade.Rules;

// Cura convencional de alvo único ou área arbitrada, dados físicos declarados pelo mestre.
// Não resolve ataque, resistência ou RNG; o ledger de saúde continua autoritativo.
internal static class VoxHealingRules
{
    internal static bool ValidDiceEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Heal
        && effect.VoxDice is { Count: >= 1 and <= 100, Sides: >= 2 and <= 1000 }
        && effect.Amount is null && (effect.OnResult is "always" or "manual")
        && effect.HealingMethod == HealingMethod.Cure && effect.ReferenceId is null
        && effect.DamageKind is null && effect.Restrictions == HealingRestriction.None
        && effect.PropertyAction is null && effect.PropertyValue is null && effect.VoxDamageType is null;

    internal static bool Area(ManifestationDefinition d) => d.Targeting.Area == "gm-selected" && d.Targeting.Resolution == ResolutionKind.Manual;

    internal static bool Supported(ManifestationDefinition d) => string.IsNullOrWhiteSpace(d.Activation.Trigger) && SupportedShape(d);

    // A reação numérica neste recorte é autocura única, antes da resolução do ataque.
    internal static bool SupportedReaction(ManifestationDefinition d) => d.Activation.ActionCost == "reaction"
        && d.Activation.Trigger == "incoming-attack" && string.IsNullOrWhiteSpace(d.Targeting.Area)
        && d.Effects is { Length: 1 } && SupportedShape(d);

    private static bool SupportedShape(ManifestationDefinition d) => d.Targeting.Resolution == ResolutionKind.Manual && (string.IsNullOrWhiteSpace(d.Targeting.Area) || Area(d))
        && d.Targeting.Attribute is null && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense)
        && d.Effects.Count(e => e.VoxDice is not null) == 1
        && d.Effects.All(e => e.Operation == EffectOperation.Manual || ValidDiceEffect(e))
        && (!Area(d) || d.Effects.Length == 1);

    internal static bool ValidTarget(CampaignState state, Guid[] targets) => targets.Length == 1
        && state.Characters.Any(c => c.Id == targets[0] && c.Sheet?.Resources?.Health is not null);

    internal static bool ValidTargets(CampaignState state, Guid[] targets, ManifestationDefinition d) => Area(d)
        ? targets.Length is > 0 and <= 100 && targets.Distinct().Count() == targets.Length
            && targets.All(t => ValidTarget(state, [t]))
        : ValidTarget(state, targets);

    internal static Result<VoxHealingCast> Prepare(SheetState sheet, ManifestationDefinition d, VoxRecitationTrace? recitation)
    {
        if (!CombatMath.Available(sheet, AttributeKind.Intelligence)) return Result<VoxHealingCast>.Fail("vox_healing_intelligence_unavailable");
        var intelligence = CombatMath.Attribute(sheet, AttributeKind.Intelligence);
        if (intelligence <= 0) return Result<VoxHealingCast>.Fail("vox_healing_intelligence_unavailable");
        var preparation = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, d, recitation is not null);
        if (!preparation.IsSuccess) return Result<VoxHealingCast>.Fail(preparation.Error!);
        var p = preparation.Value!;
        return Result<VoxHealingCast>.Success(new(intelligence, p.MasteryRank, p.ExtraDice, p.MagnitudeMultiplier, Area(d)));
    }

    internal static Result<decimal> Magnitude(ManifestationInstance instance, StructuredEffect effect, AssetChange change)
    {
        if (!ValidDiceEffect(effect) || effect.VoxDice is not { } dice || instance.VoxHealing is not { } cast
            || instance.Targets.Length != 1 || change.CharacterId != instance.Targets[0]
            || change.VoxRolls is not { } rolls || rolls.Length != dice.Count + cast.ExtraDice
            || rolls.Any(r => r < 1 || r > dice.Sides) || !change.ManualAcknowledgement
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                CharacterId: change.CharacterId, EffectOrder: effect.Order, HealingParcelIds: change.HealingParcelIds,
                ManualAcknowledgement: true, VoxRolls: rolls))
            return Result<decimal>.Fail("invalid_vox_healing_resolution");
        return Result<decimal>.Success(checked(rolls.Sum() * cast.Intelligence / 100m * cast.MagnitudeMultiplier));
    }

    internal sealed record AreaCandidate(CampaignState State, VoxHealingReceipt[] Receipts);

    internal static Result<AreaCandidate> ResolveArea(CampaignState state, Guid commandId, ManifestationInstance instance,
        StructuredEffect effect, AssetChange change, VoxAreaExclusion[] exclusions)
    {
        if (instance.VoxHealing is not { Area: true } || change.VoxAreaHealingTargets is not { Length: > 0 and <= 100 } targets
            || targets.Length != instance.Targets.Length || targets.Any(t => t is null || t.ParcelIds is not { Length: > 0 } || t.ParcelIds.Any(string.IsNullOrWhiteSpace))
            || targets.Select(t => t.TargetId).Distinct().Count() != targets.Length
            || !targets.Select(t => t.TargetId).ToHashSet().SetEquals(instance.Targets)
            || change.VoxRolls is not { } rolls || !change.ManualAcknowledgement
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                EffectOrder: effect.Order, ManualAcknowledgement: true, VoxRolls: rolls, VoxAreaHealingTargets: targets))
            return Result<AreaCandidate>.Fail("invalid_vox_area_healing_resolution");
        if (state.Table?.Paused == true || !TableRules.SafeBoundary(state, instance.Id)
            || !(state.Assets?.Scopes ?? []).Any(scope => scope.Id == instance.ActivationTrace?.ScopeId && scope.End is null))
            return Result<AreaCandidate>.Fail("vox_healing_window_closed");
        var receipts = new List<VoxHealingReceipt>();
        foreach (var target in instance.Targets)
        {
            var single = instance with { Targets = [target] };
            var request = change with
            {
                CharacterId = target,
                VoxAreaHealingTargets = null,
                HealingParcelIds = targets.Single(t => t.TargetId == target).ParcelIds
            };
            var magnitude = Magnitude(single, effect, request);
            if (!magnitude.IsSuccess) return Result<AreaCandidate>.Fail(magnitude.Error!);
            if (exclusions.Any(e => e.TargetId == target)) continue;
            var before = state.Characters.SingleOrDefault(c => c.Id == target)?.Sheet?.CurrentHp;
            if (before is null) return Result<AreaCandidate>.Fail("health_not_recorded");
            var applied = ManifestationEffects.Apply(state, commandId, single, effect with { Amount = magnitude.Value, VoxDice = null }, request);
            if (!applied.IsSuccess) return Result<AreaCandidate>.Fail(applied.Error!);
            state = applied.Value!;
            var after = state.Characters.Single(c => c.Id == target).Sheet!.CurrentHp!.Value;
            receipts.Add(new(effect.Order, target, rolls.ToArray(), magnitude.Value, after - before.Value));
        }
        return Result<AreaCandidate>.Success(new(state, receipts.ToArray()));
    }
}
