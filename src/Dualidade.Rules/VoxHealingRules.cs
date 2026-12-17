using Dualidade.Domain;

namespace Dualidade.Rules;

// Primeiro executor numérico: cura convencional de um alvo, dados físicos declarados pelo mestre.
// Não resolve ataque, resistência, área ou RNG; o ledger de saúde continua autoritativo.
internal static class VoxHealingRules
{
    internal static bool ValidDiceEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Heal
        && effect.VoxDice is { Count: >= 1 and <= 100, Sides: >= 2 and <= 1000 }
        && effect.Amount is null && (effect.OnResult is "always" or "manual")
        && effect.HealingMethod == HealingMethod.Cure && effect.ReferenceId is null
        && effect.DamageKind is null && effect.Restrictions == HealingRestriction.None
        && effect.PropertyAction is null && effect.PropertyValue is null && effect.VoxDamageType is null;

    internal static bool Supported(ManifestationDefinition d) => string.IsNullOrWhiteSpace(d.Activation.Trigger)
        && d.Targeting.Resolution == ResolutionKind.Manual && string.IsNullOrWhiteSpace(d.Targeting.Area)
        && d.Targeting.RangeMetres is null && !d.Targeting.LineOfSight && !d.Targeting.LineOfEffect
        && d.Targeting.Attribute is null && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense)
        && d.Effects.Count(e => e.VoxDice is not null) == 1
        && d.Effects.All(e => e.Operation == EffectOperation.Manual || ValidDiceEffect(e));

    internal static bool ValidTarget(CampaignState state, Guid[] targets) => targets.Length == 1
        && state.Characters.Any(c => c.Id == targets[0] && c.Sheet?.Resources?.Health is not null);

    internal static Result<VoxHealingCast> Prepare(SheetState sheet, ManifestationDefinition d, VoxRecitationTrace? recitation)
    {
        if (!CombatMath.Available(sheet, AttributeKind.Intelligence)) return Result<VoxHealingCast>.Fail("vox_healing_intelligence_unavailable");
        var intelligence = CombatMath.Attribute(sheet, AttributeKind.Intelligence);
        if (intelligence <= 0) return Result<VoxHealingCast>.Fail("vox_healing_intelligence_unavailable");
        var preparation = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, d, recitation is not null);
        if (!preparation.IsSuccess) return Result<VoxHealingCast>.Fail(preparation.Error!);
        var p = preparation.Value!;
        return Result<VoxHealingCast>.Success(new(intelligence, p.MasteryRank, p.ExtraDice, p.MagnitudeMultiplier));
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
}
