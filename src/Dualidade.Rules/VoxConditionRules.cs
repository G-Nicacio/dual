using Dualidade.Domain;

namespace Dualidade.Rules;

// Condição não periódica já normalizada pelo combate, com resistência binária.
// Não renova nem empilha uma condição homônima existente; duração fixada no catálogo.
internal static class VoxConditionRules
{
    internal sealed record Candidate(CampaignState State, VoxConditionReceipt Receipt);

    internal static bool ValidEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Condition
        && effect.VoxCondition is { Remaining: > 0 and < int.MaxValue } condition && Enum.IsDefined(condition.Unit)
        && condition.DefinitionId is "stunned" or "paralyzed" or "immobilized" or "silenced" or "slowed" or "exhausted" or "disoriented" or "pain" or "blind" or "dazzled"
        && effect.OnResult == "always" && effect.Amount is null && effect.ReferenceId is null
        && effect.DamageKind is null && effect.Restrictions == HealingRestriction.None && effect.HealingMethod == HealingMethod.Cure
        && effect.PropertyAction is null && effect.PropertyValue is null && effect.PropertyDurationSeconds is null
        && effect.TargetProperty is null && effect.CapabilitySeal is null
        && effect.VoxDice is null && effect.VoxDamageType is null && effect.VoxIntegrityRepair is null;

    internal static bool Supported(ManifestationDefinition d) => d.Effects is { Length: 1 } && ValidEffect(d.Effects[0])
        && string.IsNullOrWhiteSpace(d.Activation.Trigger) && d.Targeting.Resolution == ResolutionKind.Save
        && d.Targeting.Attribute is not null && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense)
        && string.IsNullOrWhiteSpace(d.Targeting.Area) && d.Targeting.RangeMetres is null
        && !d.Targeting.LineOfSight && !d.Targeting.LineOfEffect;

    internal static Result<Encounter> ValidateTarget(CampaignState state, Guid casterId, Guid[] targets, ManifestationDefinition d)
    {
        if (!VoxHealingRules.ValidTarget(state, targets) || targets[0] == casterId)
            return Result<Encounter>.Fail("vox_condition_single_target_required");
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended);
        if (encounter is null || encounter.RuleVersion != CombatEngine.Version
            || !encounter.Participants.Any(p => p.Profile.CharacterId == casterId)
            || !encounter.Participants.Any(p => p.Profile.CharacterId == targets[0]))
            return Result<Encounter>.Fail("vox_condition_requires_encounter");
        var caster = CombatValidation.Sheet(state, casterId);
        var target = CombatValidation.Sheet(state, targets[0]);
        if (!CombatMath.Available(caster, AttributeKind.Intelligence) || CombatMath.Attribute(caster, AttributeKind.Intelligence) <= 0)
            return Result<Encounter>.Fail("vox_condition_intelligence_unavailable");
        if (!CombatValidation.Living(target) || target.Resources?.Health?.Frozen != false)
            return Result<Encounter>.Fail("vox_condition_target_unavailable");
        if (d.Targeting.Attribute is not { } attribute || !CombatMath.Available(target, attribute))
            return Result<Encounter>.Fail("vox_condition_save_attribute_unavailable");
        return Result<Encounter>.Success(encounter);
    }

    internal static Result<VoxConditionCast> Prepare(CampaignState state, Guid casterId, Guid[] targets,
        ManifestationDefinition d, VoxRecitationTrace? recitation)
    {
        var valid = ValidateTarget(state, casterId, targets, d);
        if (!valid.IsSuccess) return Result<VoxConditionCast>.Fail(valid.Error!);
        var encounter = valid.Value!;
        if (encounter.Turn is not { } turn || turn.CharacterId != casterId || VoxDamageRules.TurnSequence(encounter) is not { } sequence)
            return Result<VoxConditionCast>.Fail("not_your_turn");
        var sheet = CombatValidation.Sheet(state, casterId);
        var preparation = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, d, recitation is not null);
        if (!preparation.IsSuccess) return Result<VoxConditionCast>.Fail(preparation.Error!);
        return Result<VoxConditionCast>.Success(new(11 + CombatMath.Mod(sheet, AttributeKind.Intelligence) + preparation.Value!.AccuracyBonus,
            d.Targeting.Attribute!.Value, encounter.Id, encounter.Round, turn.Extra, sequence));
    }

    internal static Result<Candidate> Resolve(CampaignState state, Guid commandId, ManifestationInstance instance, StructuredEffect effect, AssetChange change)
    {
        if (!ValidEffect(effect) || effect.VoxCondition is not { } spec || instance.VoxCondition is not { } cast
            || instance.Targets is not { Length: 1 } || change.CharacterId != instance.Targets[0]
            || change.VoxResolutionRoll is not { } natural || natural is < 1 or > 20 || !change.ManualAcknowledgement
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                CharacterId: change.CharacterId, EffectOrder: effect.Order, ManualAcknowledgement: true, VoxResolutionRoll: natural))
            return Result<Candidate>.Fail("invalid_vox_condition_resolution");
        var targetId = instance.Targets[0];
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Id == cast.EncounterId && e.Started && !e.Ended);
        if (state.Table?.Paused == true || !TableRules.SafeBoundary(state, instance.Id) || encounter is null
            || encounter.Round != cast.Round || VoxDamageRules.TurnSequence(encounter) != cast.TurnSequence
            || encounter.Turn is not { } turn || turn.CharacterId != instance.CasterId || turn.Extra != cast.ExtraTurn
            || instance.ActivationTrace?.ScopeId != encounter.ScopeId || !encounter.Participants.Any(p => p.Profile.CharacterId == targetId)
            || !(state.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null))
            return Result<Candidate>.Fail("vox_condition_window_closed");
        var target = CombatValidation.Sheet(state, targetId);
        if (!CombatValidation.Living(target) || target.Resources?.Health?.Frozen != false)
            return Result<Candidate>.Fail("vox_condition_target_unavailable");
        if (!CombatMath.Available(target, cast.Attribute)) return Result<Candidate>.Fail("vox_condition_save_attribute_unavailable");
        var total = natural + CombatMath.Mod(target, cast.Attribute);
        var resisted = total >= cast.Difficulty;
        string? conditionId = null;
        if (!resisted && !(CombatValidation.Participant(encounter, targetId).Conditions ?? []).Any(c => c.DefinitionId == spec.DefinitionId))
        {
            conditionId = "vox:" + commandId.ToString("N");
            var session = new CombatSession(state, encounter, commandId, null);
            session.AddCondition(targetId, new(conditionId, spec.DefinitionId, instance.DefinitionSource, instance.CasterId,
                Remaining: spec.Remaining, Unit: spec.Unit, KnownToController: true));
            state = session.Finish();
        }
        return Result<Candidate>.Success(new(state, new(effect.Order, targetId, natural, total, cast.Difficulty,
            resisted, conditionId is not null, spec.DefinitionId, conditionId)));
    }
}
