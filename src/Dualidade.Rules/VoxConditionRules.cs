using Dualidade.Domain;

namespace Dualidade.Rules;

// Condição comum ou sangramento graduado explícito, normalizados pelo combate, com resistência binária.
// Não renova nem empilha uma condição homônima existente. Remoção explícita: uma condição comum finita, sem resistência.
internal static class VoxConditionRules
{
    internal sealed record Candidate(CampaignState State, VoxConditionReceipt Receipt);

    internal static bool ValidEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Condition
        && effect.VoxCondition is { } condition && Enum.IsDefined(condition.Unit)
        && (condition.Remove ? condition.Remaining == 0 && condition.Unit == TickUnit.TargetTurn : condition.Remaining is > 0 and < int.MaxValue)
        && (condition.DefinitionId == "vox-periodic-damage"
            ? !condition.Remove && condition.Unit == TickUnit.TargetTurn && condition.BleedingGrade is null
                && condition.PeriodicDamage is { Dice: { Count: >= 1 and <= 100, Sides: >= 2 and <= 1000 }, Type: DamageType.Physical or DamageType.Radiant or DamageType.Other }
            : condition.PeriodicDamage is null && (condition.DefinitionId == "bleeding"
                ? !condition.Remove && condition.Unit == TickUnit.TargetTurn && condition.BleedingGrade is >= 1 and <= 3
                : condition.BleedingGrade is null && (condition.DefinitionId is "stunned" or "paralyzed" or "immobilized" or "silenced" or "slowed" or "exhausted" or "disoriented" or "pain" or "blind" or "dazzled")))
        && effect.OnResult == "always" && effect.Amount is null && effect.ReferenceId is null
        && effect.DamageKind is null && effect.Restrictions == HealingRestriction.None && effect.HealingMethod == HealingMethod.Cure
        && effect.PropertyAction is null && effect.PropertyValue is null && effect.PropertyDurationSeconds is null
        && effect.TargetProperty is null && effect.CapabilitySeal is null
        && effect.VoxDice is null && effect.VoxDamageType is null && effect.VoxIntegrityRepair is null;

    internal static bool Area(ManifestationDefinition d) => d.Targeting.Area == "gm-selected" && d.Targeting.Resolution == ResolutionKind.Save;

    internal static bool Supported(ManifestationDefinition d) => d.Effects is { Length: 1 } && ValidEffect(d.Effects[0])
        && string.IsNullOrWhiteSpace(d.Activation.Trigger) && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense)
        && (d.Effects[0].VoxCondition!.Remove
            ? d.Targeting.Resolution == ResolutionKind.Manual && d.Targeting.Attribute is null && string.IsNullOrWhiteSpace(d.Targeting.Area)
            : d.Targeting.Resolution == ResolutionKind.Save && d.Targeting.Attribute is not null
                && (string.IsNullOrWhiteSpace(d.Targeting.Area) || Area(d)));

    internal static Result<Encounter> ValidateTarget(CampaignState state, Guid casterId, Guid[] targets, ManifestationDefinition d)
    {
        if (Area(d))
        {
            if (targets.Length is < 1 or > 100 || targets.Distinct().Count() != targets.Length
                || targets.Contains(casterId) || targets.Any(t => !VoxHealingRules.ValidTarget(state, [t])))
                return Result<Encounter>.Fail("vox_area_targets_invalid");
        }
        else if (!VoxHealingRules.ValidTarget(state, targets) || targets[0] == casterId && !d.Effects[0].VoxCondition!.Remove)
            return Result<Encounter>.Fail("vox_condition_single_target_required");
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended);
        if (encounter is null || encounter.RuleVersion != CombatEngine.Version
            || !encounter.Participants.Any(p => p.Profile.CharacterId == casterId)
            || targets.Any(t => !encounter.Participants.Any(p => p.Profile.CharacterId == t)))
            return Result<Encounter>.Fail("vox_condition_requires_encounter");
        var caster = CombatValidation.Sheet(state, casterId);
        if (!CombatMath.Available(caster, AttributeKind.Intelligence) || CombatMath.Attribute(caster, AttributeKind.Intelligence) <= 0)
            return Result<Encounter>.Fail("vox_condition_intelligence_unavailable");
        foreach (var targetId in targets)
        {
            var target = CombatValidation.Sheet(state, targetId);
            if (!CombatValidation.Living(target) || target.Resources?.Health?.Frozen != false)
                return Result<Encounter>.Fail("vox_condition_target_unavailable");
            if (!d.Effects[0].VoxCondition!.Remove && (d.Targeting.Attribute is not { } attribute || !CombatMath.Available(target, attribute)))
                return Result<Encounter>.Fail("vox_condition_save_attribute_unavailable");
        }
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
        var p = preparation.Value!;
        var spec = d.Effects[0].VoxCondition!;
        var periodic = spec.PeriodicDamage is null ? null : new VoxPeriodicCast(CombatMath.Attribute(sheet, AttributeKind.Intelligence), p.ExtraDice, p.MagnitudeMultiplier);
        return Result<VoxConditionCast>.Success(new(spec.Remove ? 0 : 11 + CombatMath.Mod(sheet, AttributeKind.Intelligence) + p.AccuracyBonus,
            d.Targeting.Attribute, encounter.Id, encounter.Round, turn.Extra, sequence, Area(d), periodic));
    }

    private static Result<Encounter> ValidateWindow(CampaignState state, ManifestationInstance instance, VoxConditionCast cast)
    {
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Id == cast.EncounterId && e.Started && !e.Ended);
        if (state.Table?.Paused == true || !TableRules.SafeBoundary(state, instance.Id) || encounter is null
            || encounter.Round != cast.Round || VoxDamageRules.TurnSequence(encounter) != cast.TurnSequence
            || encounter.Turn is not { } turn || turn.CharacterId != instance.CasterId || turn.Extra != cast.ExtraTurn
            || instance.ActivationTrace?.ScopeId != encounter.ScopeId || instance.Targets.Any(t => !encounter.Participants.Any(p => p.Profile.CharacterId == t))
            || !(state.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null))
            return Result<Encounter>.Fail("vox_condition_window_closed");
        return Result<Encounter>.Success(encounter);
    }

    internal static Result<Candidate> Resolve(CampaignState state, Guid commandId, ManifestationInstance instance, StructuredEffect effect, AssetChange change)
    {
        if (!ValidEffect(effect) || effect.VoxCondition is not { } spec || instance.VoxCondition is not { } cast
            || instance.Targets is not { Length: 1 } || change.CharacterId != instance.Targets[0]
            || !change.ManualAcknowledgement
            || (spec.Remove ? cast.Attribute is not null || cast.Area || change.VoxResolutionRoll is not null
                : cast.Attribute is null || change.VoxResolutionRoll is not (>= 1 and <= 20))
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                CharacterId: change.CharacterId, EffectOrder: effect.Order, ManualAcknowledgement: true, VoxResolutionRoll: change.VoxResolutionRoll, VoxRolls: change.VoxRolls))
            return Result<Candidate>.Fail("invalid_vox_condition_resolution");
        decimal? periodicMagnitude = null;
        if (spec.PeriodicDamage is { } periodic)
        {
            if (cast.PeriodicDamage is not { } snapshot || change.VoxRolls is not { } rolls
                || rolls.Length != periodic.Dice.Count + snapshot.ExtraDice || rolls.Any(r => r < 1 || r > periodic.Dice.Sides))
                return Result<Candidate>.Fail("invalid_vox_periodic_rolls");
            periodicMagnitude = checked(rolls.Sum() * snapshot.Intelligence / 100m * snapshot.MagnitudeMultiplier);
        }
        else if (change.VoxRolls is not null || cast.PeriodicDamage is not null)
            return Result<Candidate>.Fail("invalid_vox_condition_resolution");
        var targetId = instance.Targets[0];
        var window = ValidateWindow(state, instance, cast);
        if (!window.IsSuccess) return Result<Candidate>.Fail(window.Error!);
        var encounter = window.Value!;
        var target = CombatValidation.Sheet(state, targetId);
        if (!CombatValidation.Living(target) || target.Resources?.Health?.Frozen != false)
            return Result<Candidate>.Fail("vox_condition_target_unavailable");
        if (spec.Remove)
        {
            // Sem remover condições independentes, permanentes, periódicas ou de ressurgimento.
            var conditions = CombatValidation.Participant(encounter, targetId).Conditions ?? [];
            var index = Array.FindIndex(conditions, c => c.DefinitionId == spec.DefinitionId && !c.Independent
                && c.Remaining is > 0 and < int.MaxValue && c.PeriodicHpFraction == 0 && c.VoxPeriodicMagnitude is null && c.Id != CombatResurgenceRules.AwakeningConditionId);
            var removable = index >= 0 ? conditions[index] : null;
            if (removable is not null)
            {
                var removal = new CombatSession(state, encounter, commandId, null);
                removal.SetParticipant(targetId, p => p with { Conditions = conditions.Where((_, i) => i != index).ToArray() });
                removal.Event("condition_removed", actor: instance.CasterId, target: targetId, message: "Condição removida por manifestação.");
                state = removal.Finish();
            }
            return Result<Candidate>.Success(new(state, new(effect.Order, targetId, 0, 0, 0,
                false, removable is not null, spec.DefinitionId, removable?.Id, Removal: true)));
        }
        if (cast.Attribute is not { } attribute || !CombatMath.Available(target, attribute))
            return Result<Candidate>.Fail("vox_condition_save_attribute_unavailable");
        var natural = change.VoxResolutionRoll!.Value;
        var total = natural + CombatMath.Mod(target, attribute);
        var resisted = total >= cast.Difficulty;
        string? conditionId = null;
        if (!resisted && !(CombatValidation.Participant(encounter, targetId).Conditions ?? []).Any(c => c.DefinitionId == spec.DefinitionId))
        {
            conditionId = "vox:" + commandId.ToString("N") + (cast.Area ? ":" + targetId.ToString("N") : "");
            var session = new CombatSession(state, encounter, commandId, null);
            session.AddCondition(targetId, new(conditionId, spec.DefinitionId, instance.DefinitionSource, instance.CasterId,
                Grade: spec.BleedingGrade ?? 1, Remaining: spec.Remaining, Unit: spec.Unit, KnownToController: true,
                PeriodicType: spec.PeriodicDamage?.Type ?? DamageType.Physical, VoxPeriodicMagnitude: periodicMagnitude),
                allowVoxPeriodic: periodicMagnitude is not null);
            state = session.Finish();
        }
        return Result<Candidate>.Success(new(state, new(effect.Order, targetId, natural, total, cast.Difficulty,
            resisted, conditionId is not null, spec.DefinitionId, conditionId,
            PeriodicRolls: change.VoxRolls?.ToArray(), PeriodicMagnitude: periodicMagnitude)));
    }

    internal sealed record AreaCandidate(CampaignState State, VoxConditionReceipt[] Receipts);

    internal static Result<AreaCandidate> ResolveArea(CampaignState state, Guid commandId, ManifestationInstance instance,
        StructuredEffect effect, AssetChange change, VoxAreaExclusion[] exclusions)
    {
        if (instance.VoxCondition is not { Area: true } cast || change.VoxAreaSaves is not { Length: > 0 and <= 100 } saves
            || saves.Length != instance.Targets.Length || saves.Any(s => s is null || s.Natural is < 1 or > 20)
            || saves.Select(s => s.TargetId).Distinct().Count() != saves.Length
            || !saves.Select(s => s.TargetId).ToHashSet().SetEquals(instance.Targets) || !change.ManualAcknowledgement
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                EffectOrder: effect.Order, ManualAcknowledgement: true, VoxAreaSaves: saves, VoxRolls: change.VoxRolls))
            return Result<AreaCandidate>.Fail("invalid_vox_area_condition_resolution");
        if (!ValidEffect(effect) || effect.VoxCondition is not { Remove: false } spec || cast.Attribute is null)
            return Result<AreaCandidate>.Fail("invalid_vox_condition_resolution");
        if (spec.PeriodicDamage is { } periodic)
        {
            if (cast.PeriodicDamage is not { } snapshot || change.VoxRolls is not { } rolls
                || rolls.Length != periodic.Dice.Count + snapshot.ExtraDice || rolls.Any(r => r < 1 || r > periodic.Dice.Sides))
                return Result<AreaCandidate>.Fail("invalid_vox_periodic_rolls");
        }
        else if (change.VoxRolls is not null || cast.PeriodicDamage is not null)
            return Result<AreaCandidate>.Fail("invalid_vox_condition_resolution");
        var window = ValidateWindow(state, instance, cast);
        if (!window.IsSuccess) return Result<AreaCandidate>.Fail(window.Error!);
        var receipts = new List<VoxConditionReceipt>();
        foreach (var target in instance.Targets)
        {
            if (exclusions.Any(e => e.TargetId == target)) continue;
            var single = instance with { Targets = [target] };
            var request = change with
            {
                CharacterId = target,
                VoxAreaSaves = null,
                VoxResolutionRoll = saves.Single(s => s.TargetId == target).Natural
            };
            var applied = Resolve(state, commandId, single, effect, request);
            if (!applied.IsSuccess) return Result<AreaCandidate>.Fail(applied.Error!);
            state = applied.Value!.State;
            receipts.Add(applied.Value!.Receipt);
        }
        return Result<AreaCandidate>.Success(new(state, receipts.ToArray()));
    }
}
