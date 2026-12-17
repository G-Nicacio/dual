using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte: ataque contra CA passiva ou resistência binária por atributo, um alvo em combate.
// Dados físicos declarados pelo mestre. Sem Eco, reação defensiva, área ou anatomia automática.
internal static class VoxDamageRules
{
    internal sealed record Candidate(CampaignState State, VoxDamageReceipt Receipt);

    internal static bool ValidDiceEffect(StructuredEffect effect) => effect.Operation == EffectOperation.Damage
        && effect.VoxDice is { Count: >= 1 and <= 100, Sides: >= 2 and <= 1000 }
        && effect.VoxDamageType is DamageType.Physical or DamageType.Radiant or DamageType.Other
        && effect.Amount is null && effect.OnResult == "always" && effect.ReferenceId is null
        && effect.DamageKind is null && effect.Restrictions == HealingRestriction.None
        && effect.HealingMethod == HealingMethod.Cure && effect.PropertyAction is null && effect.PropertyValue is null;

    internal static bool Supported(ManifestationDefinition d) => d.Effects is { Length: 1 } && ValidDiceEffect(d.Effects[0])
        && string.IsNullOrWhiteSpace(d.Activation.Trigger) && string.IsNullOrWhiteSpace(d.Targeting.Area)
        && d.Targeting.RangeMetres is null && !d.Targeting.LineOfSight && !d.Targeting.LineOfEffect
        && d.Targeting.Difficulty is null && string.IsNullOrWhiteSpace(d.Targeting.Defense)
        && (d.Targeting.Resolution == ResolutionKind.Attack && (d.Targeting.Attribute is null or AttributeKind.Intelligence)
            || d.Targeting.Resolution == ResolutionKind.Save && d.Targeting.Attribute is not null);

    internal static Result<Encounter> ValidateTarget(CampaignState state, Guid casterId, Guid[] targets, ManifestationDefinition d)
    {
        if (!VoxHealingRules.ValidTarget(state, targets) || targets[0] == casterId)
            return Result<Encounter>.Fail("vox_damage_single_target_required");
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended);
        if (encounter is null || encounter.RuleVersion != CombatEngine.Version
            || !encounter.Participants.Any(p => p.Profile.CharacterId == casterId)
            || !encounter.Participants.Any(p => p.Profile.CharacterId == targets[0]))
            return Result<Encounter>.Fail("vox_damage_requires_encounter");
        var caster = CombatValidation.Sheet(state, casterId);
        var target = CombatValidation.Sheet(state, targets[0]);
        if (!CombatMath.Available(caster, AttributeKind.Intelligence) || CombatMath.Attribute(caster, AttributeKind.Intelligence) <= 0)
            return Result<Encounter>.Fail("vox_damage_intelligence_unavailable");
        if (d.Targeting.Resolution == ResolutionKind.Save && d.Targeting.Attribute is { } attribute && !CombatMath.Available(target, attribute))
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
            d.Targeting.Resolution == ResolutionKind.Save ? d.Targeting.Attribute : null, encounter.Id, encounter.Round, turn.Extra, sheet.Level, sequence));
    }

    internal static Result<Candidate> Resolve(CampaignState state, ManifestationInstance instance, StructuredEffect effect, AssetChange change)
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
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Id == cast.EncounterId && e.Started && !e.Ended);
        if (state.Table?.Paused == true || encounter is null || encounter.Round != cast.Round || encounter.RoundDue
            || TurnSequence(encounter) != cast.TurnSequence || instance.ActivationTrace?.ScopeId != encounter.ScopeId
            || encounter.Pending is not null || encounter.Turn is not { } turn || turn.CharacterId != instance.CasterId || turn.Extra != cast.ExtraTurn
            || state.Timeline?.Decision is not null || state.Timeline?.ActiveRestId is not null || state.Arena?.Instance?.Trajectory is not null
            || !encounter.Participants.Any(p => p.Profile.CharacterId == targetId)
            || !(state.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null))
            return Result<Candidate>.Fail("vox_damage_window_closed");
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
            total = natural + CombatMath.Mod(target, attribute);
            hit = total < difficulty;
        }
        else return Result<Candidate>.Fail("vox_damage_save_attribute_unavailable");
        var magnitude = checked(rolls.Sum() * cast.Intelligence / 100m * cast.MagnitudeMultiplier);
        DamageResolution? resolved = null;
        decimal lost = 0;
        if (hit)
        {
            var mitigation = (profile.Mitigations ?? []).ToList();
            if (profile.ArmorId is { } armorId && CombatValidation.Equipment(state, targetId, armorId, ItemKind.Armor).IsSuccess)
            {
                var armor = state.Assets!.Items!.Single(i => i.Id == armorId);
                var model = state.Assets!.Catalog!.Items!.Single(m => m.Id == armor.ModelId && m.Version == armor.ModelVersion);
                if (model.Defense is { } defense) mitigation.Add(new("armor:" + armorId, model.Source, defense.MitigationFraction));
            }
            var damage = CombatMath.Damage([new(type, magnitude)], profile.Traits ?? [], mitigation.ToArray(), SheetRules.HpMaximum(target),
                offensiveMultiplier: critical ? CombatMath.CriticalMultiplier(cast.Level, false, profile.CriticalExtraResistance) : 1);
            if (!damage.IsSuccess) return Result<Candidate>.Fail(damage.Error!);
            resolved = damage.Value!;
            var impact = CombatImpactRules.ApplyResolved(target, resolved, instance.Id + ":effect:" + effect.Order,
                state.Timeline?.Seconds ?? 0, critical, [new DamageComponentSource(instance.CasterId, instance.Id, instance.DefinitionId, instance.DefinitionVersion)]);
            if (!impact.IsSuccess) return Result<Candidate>.Fail(impact.Error!);
            var candidate = impact.Value!;
            var valid = EnergyRules.Validate(candidate.Sheet);
            if (!valid.IsSuccess) return Result<Candidate>.Fail(valid.Error!);
            lost = candidate.Applied;
            state = state with { Characters = state.Characters.Select(c => c.Id == targetId ? c with { Sheet = candidate.Sheet } : c).ToList() };
        }
        return Result<Candidate>.Success(new(state, new(effect.Order, targetId, natural, total, difficulty, hit, critical, rolls.ToArray(), magnitude, resolved, lost)));
    }
}
