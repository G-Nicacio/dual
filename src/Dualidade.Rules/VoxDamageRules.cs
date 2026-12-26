using Dualidade.Domain;

namespace Dualidade.Rules;

// Ataque contra CA passiva ou resistência por atributo, com meia magnitude opcional no sucesso. Área arbitrada: somente resistência.
// Dados físicos declarados pelo mestre. Sem Eco, reação defensiva ou anatomia automática.
internal static class VoxDamageRules
{
    internal sealed record Candidate(CampaignState State, VoxDamageReceipt Receipt);

    internal static bool ValidDiceEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Damage
        && effect.VoxDice is { Count: >= 1 and <= 100, Sides: >= 2 and <= 1000 }
        && effect.VoxDamageType is DamageType.Physical or DamageType.Radiant or DamageType.Other
        && effect.Amount is null && effect.OnResult == "always" && effect.ReferenceId is null
        && effect.DamageKind is null && effect.Restrictions == HealingRestriction.None
        && effect.HealingMethod == HealingMethod.Cure && effect.PropertyAction is null && effect.PropertyValue is null;

    // Identificador explícito de adaptador, não interpretação de geometria em texto livre.
    internal static bool Area(ManifestationDefinition d) => d.Targeting.Area == "gm-selected" && d.Targeting.Resolution == ResolutionKind.Save;

    internal static bool Supported(ManifestationDefinition d) => d.Effects is { Length: 1 } && ValidDiceEffect(d.Effects[0])
        && string.IsNullOrWhiteSpace(d.Activation.Trigger) && (string.IsNullOrWhiteSpace(d.Targeting.Area) || Area(d))
        && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense)
        && (!d.Targeting.VoxHalfDamageOnSave || d.Targeting.Resolution == ResolutionKind.Save)
        && (d.Targeting.Resolution == ResolutionKind.Attack && (d.Targeting.Attribute is null or AttributeKind.Intelligence)
            || d.Targeting.Resolution == ResolutionKind.Save && d.Targeting.Attribute is not null);

    internal static Result<Encounter> ValidateTarget(CampaignState state, Guid casterId, Guid[] targets, ManifestationDefinition d)
    {
        if (Area(d))
        {
            if (targets.Length is < 1 or > 100 || targets.Distinct().Count() != targets.Length
                || targets.Contains(casterId) || targets.Any(t => !VoxHealingRules.ValidTarget(state, [t])))
                return Result<Encounter>.Fail("vox_area_targets_invalid");
        }
        else if (!VoxHealingRules.ValidTarget(state, targets) || targets[0] == casterId)
            return Result<Encounter>.Fail("vox_damage_single_target_required");
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended);
        if (encounter is null || encounter.RuleVersion != CombatEngine.Version
            || !encounter.Participants.Any(p => p.Profile.CharacterId == casterId)
            || targets.Any(t => !encounter.Participants.Any(p => p.Profile.CharacterId == t)))
            return Result<Encounter>.Fail("vox_damage_requires_encounter");
        var caster = CombatValidation.Sheet(state, casterId);
        if (!CombatMath.Available(caster, AttributeKind.Intelligence) || CombatMath.Attribute(caster, AttributeKind.Intelligence) <= 0)
            return Result<Encounter>.Fail("vox_damage_intelligence_unavailable");
        if (d.Targeting.Resolution == ResolutionKind.Save && d.Targeting.Attribute is { } attribute && targets.Any(t => !CombatMath.Available(CombatValidation.Sheet(state, t), attribute)))
            return Result<Encounter>.Fail("vox_damage_save_attribute_unavailable");
        return Result<Encounter>.Success(encounter);
    }

    internal static long? TurnSequence(Encounter encounter) => (encounter.Events ?? [])
        .LastOrDefault(e => e.Kind is "turn_started" or "extra_turn_started")?.Sequence;

    internal static Result<VoxDamageCast> Prepare(CampaignState state, Guid casterId, Guid[] targets,
        ManifestationDefinition d, VoxRecitationTrace? recitation)
    {
        var valid = ValidateTarget(state, casterId, targets, d);
        if (!valid.IsSuccess) return Result<VoxDamageCast>.Fail(valid.Error!);
        var encounter = valid.Value!;
        if (encounter.Turn is not { } turn || turn.CharacterId != casterId || TurnSequence(encounter) is not { } sequence)
            return Result<VoxDamageCast>.Fail("not_your_turn");
        var sheet = CombatValidation.Sheet(state, casterId);
        var preparation = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, d, recitation is not null);
        if (!preparation.IsSuccess) return Result<VoxDamageCast>.Fail(preparation.Error!);
        var p = preparation.Value!;
        return Result<VoxDamageCast>.Success(new(CombatMath.Attribute(sheet, AttributeKind.Intelligence), p.ExtraDice,
            p.MagnitudeMultiplier, CombatMath.Mod(sheet, AttributeKind.Intelligence) + p.AccuracyBonus, d.Targeting.Resolution,
            d.Targeting.Resolution == ResolutionKind.Save ? d.Targeting.Attribute : null, encounter.Id, encounter.Round, turn.Extra, sheet.Level, sequence, Area(d), d.Targeting.VoxHalfDamageOnSave));
    }

    internal sealed record AreaCandidate(CampaignState State, VoxDamageReceipt[] Receipts);

    internal static Result<AreaCandidate> ResolveArea(CampaignState state, ManifestationInstance instance, StructuredEffect effect, AssetChange change, VoxAreaExclusion[] exclusions)
    {
        if (instance.VoxDamage is not { Area: true, Resolution: ResolutionKind.Save } cast
            || change.VoxAreaSaves is not { Length: > 0 and <= 100 } saves || saves.Length != instance.Targets.Length
            || saves.Any(s => s is null || s.Natural is < 1 or > 20) || saves.Select(s => s.TargetId).Distinct().Count() != saves.Length
            || !saves.Select(s => s.TargetId).ToHashSet().SetEquals(instance.Targets)
            || change.VoxRolls is not { } rolls || !change.ManualAcknowledgement
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                EffectOrder: effect.Order, ManualAcknowledgement: true, VoxRolls: rolls, VoxAreaSaves: saves))
            return Result<AreaCandidate>.Fail("invalid_vox_area_resolution");
        if (!TableRules.SafeBoundary(state, instance.Id)) return Result<AreaCandidate>.Fail("vox_damage_window_closed");
        if (!ValidDiceEffect(effect) || effect.VoxDice is not { } dice
            || rolls.Length != dice.Count + cast.ExtraDice || rolls.Any(r => r < 1 || r > dice.Sides))
            return Result<AreaCandidate>.Fail("invalid_vox_damage_resolution");
        var window = ValidateWindow(state, instance, cast);
        if (!window.IsSuccess) return Result<AreaCandidate>.Fail(window.Error!);
        // Shared dice and fixed targets. A geometric exclusion is not a transaction error.
        var receipts = new List<VoxDamageReceipt>();
        foreach (var target in instance.Targets)
        {
            if (exclusions.Any(e => e.TargetId == target)) continue;
            var single = instance with { Targets = [target] };
            var resolution = Resolve(state, single, effect, change with
            {
                CharacterId = target,
                VoxAreaSaves = null,
                VoxResolutionRoll = saves.Single(s => s.TargetId == target).Natural
            });
            if (!resolution.IsSuccess) return Result<AreaCandidate>.Fail(resolution.Error!);
            state = resolution.Value!.State;
            receipts.Add(resolution.Value!.Receipt);
        }
        return Result<AreaCandidate>.Success(new(state, receipts.ToArray()));
    }

    private static Result<Encounter> ValidateWindow(CampaignState state, ManifestationInstance instance, VoxDamageCast cast)
    {
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Id == cast.EncounterId && e.Started && !e.Ended);
        if (state.Table?.Paused == true || encounter is null || encounter.Round != cast.Round || encounter.RoundDue
            || TurnSequence(encounter) != cast.TurnSequence || instance.ActivationTrace?.ScopeId != encounter.ScopeId
            || encounter.Pending is not null || encounter.Turn is not { } turn || turn.CharacterId != instance.CasterId || turn.Extra != cast.ExtraTurn
            || state.Timeline?.Decision is not null || state.Timeline?.ActiveRestId is not null || state.Arena?.Instance?.Trajectory is not null
            || instance.Targets.Any(t => !encounter.Participants.Any(p => p.Profile.CharacterId == t))
            || !(state.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null))
            return Result<Encounter>.Fail("vox_damage_window_closed");
        return Result<Encounter>.Success(encounter);
    }

    internal static Result<Candidate> Resolve(CampaignState state, ManifestationInstance instance, StructuredEffect effect, AssetChange change, decimal? sharedSaveTotal = null)
    {
        if (!ValidDiceEffect(effect) || effect.VoxDice is not { } dice || effect.VoxDamageType is not { } type
            || instance.VoxDamage is not { } cast || instance.Targets is not { Length: 1 } || change.CharacterId != instance.Targets[0]
            || change.VoxResolutionRoll is not { } natural || natural is < 1 or > 20 || change.VoxRolls is not { } rolls
            || rolls.Length != dice.Count + cast.ExtraDice || rolls.Any(r => r < 1 || r > dice.Sides) || !change.ManualAcknowledgement
            || change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: change.Id, Reason: change.Reason,
                CharacterId: change.CharacterId, EffectOrder: effect.Order, ManualAcknowledgement: true,
                VoxRolls: rolls, VoxResolutionRoll: change.VoxResolutionRoll))
            return Result<Candidate>.Fail("invalid_vox_damage_resolution");
        var targetId = instance.Targets[0];
        var window = ValidateWindow(state, instance, cast);
        if (!window.IsSuccess) return Result<Candidate>.Fail(window.Error!);
        var encounter = window.Value!;
        var target = CombatValidation.Sheet(state, targetId);
        var profile = CombatValidation.Participant(encounter, targetId).Profile;
        decimal total; decimal difficulty; bool hit; bool critical = false;
        if (cast.Resolution == ResolutionKind.Attack)
        {
            var session = new CombatSession(state, encounter, Guid.Empty, null);
            difficulty = CombatAttackResolution.Defenses(session, targetId, instance.CasterId).Passive;
            total = natural + cast.AccuracyBonus;
            hit = CombatMath.Hit(natural, total, difficulty);
            critical = hit && natural == 20;
        }
        else if (cast.Resolution == ResolutionKind.Save && cast.SaveAttribute is { } attribute && CombatMath.Available(target, attribute))
        {
            difficulty = 11 + cast.AccuracyBonus;
            total = sharedSaveTotal ?? (natural + CombatMath.Mod(target, attribute));
            hit = total < difficulty;
        }
        else return Result<Candidate>.Fail("vox_damage_save_attribute_unavailable");
        var magnitude = checked(rolls.Sum() * cast.Intelligence / 100m * cast.MagnitudeMultiplier);
        DamageResolution? resolved = null;
        decimal lost = 0;
        var partial = !hit && cast.Resolution == ResolutionKind.Save && cast.HalfDamageOnSave;
        if (hit || partial)
        {
            var protection = HartowanieCombatRules.Mitigations(state, encounter, targetId, true);
            if (!protection.IsSuccess) return Result<Candidate>.Fail(protection.Error!);
            var mitigation = protection.Value!.ToList();
            if (profile.ArmorId is { } armorId && CombatValidation.Equipment(state, targetId, armorId, ItemKind.Armor).IsSuccess)
            {
                var armor = state.Assets!.Items!.Single(i => i.Id == armorId);
                var model = state.Assets!.Catalog!.Items!.Single(m => m.Id == armor.ModelId && m.Version == armor.ModelVersion);
                if (model.Defense is { } defense) mitigation.Add(new("armor:" + armorId, model.Source, defense.MitigationFraction));
            }
            var barrierSession = new CombatSession(state, encounter, Guid.Empty, null);
            var damage = BastionImpactRules.Resolve(barrierSession, targetId, [new(type, magnitude)], profile.Traits ?? [], mitigation.ToArray(), SheetRules.HpMaximum(target),
                offensiveMultiplier: partial ? .5m : critical ? CombatMath.CriticalMultiplier(cast.Level, false, profile.CriticalExtraResistance) : 1);
            if (!damage.IsSuccess) return Result<Candidate>.Fail(damage.Error!);
            resolved = damage.Value!;
            state = barrierSession.State;
            target = CombatValidation.Sheet(state, targetId);
            var impactId = instance.Id + ":effect:" + effect.Order + (cast.Area ? ":" + targetId.ToString("N") : "");
            var impact = CombatImpactRules.ApplyResolved(target, resolved, impactId,
                state.Timeline?.Seconds ?? 0, critical, [new DamageComponentSource(instance.CasterId, instance.Id, instance.DefinitionId, instance.DefinitionVersion)], campaign: state, receiver: targetId);
            if (!impact.IsSuccess) return Result<Candidate>.Fail(impact.Error!);
            var candidate = impact.Value!;
            var valid = EnergyRules.Validate(candidate.Sheet);
            if (!valid.IsSuccess) return Result<Candidate>.Fail(valid.Error!);
            lost = candidate.Applied;
            state = state with { Characters = state.Characters.Select(c => c.Id == targetId ? c with { Sheet = candidate.Sheet } : c).ToList() };
        }
        return Result<Candidate>.Success(new(state, new(effect.Order, targetId, natural, total, difficulty, hit, critical, rolls.ToArray(), magnitude, resolved is null ? null : resolved with { Stages = null }, lost, partial)));
    }
}
