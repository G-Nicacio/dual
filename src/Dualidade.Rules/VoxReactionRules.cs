using Dualidade.Domain;

namespace Dualidade.Rules;

// Resposta única do alvo a ataque declarado, sem resolver o ataque ou presumir
// uma rodada inteira de janela ficcional. Autocura tipada ou arbitragem manual.
public static class VoxReactionRules
{
    internal sealed record Candidate(CampaignState State, VoxRecitationTrace? Trace, string? Failure = null);

    internal static Result<Candidate> Prepare(CampaignState state, Guid commandId, AssetChange change, ManifestationDefinition definition)
    {
        if (commandId == Guid.Empty || change.CharacterId is not { } caster || change.VoxReaction is not { } request
            || !AssetCatalogRules.Text(request.WindowId, 100) || change.DefinitionVersion != definition.Version
            || change != new AssetChange(AssetAction.CastReactiveVox, Id: change.Id, Reason: change.Reason,
                CharacterId: caster, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
                Targets: change.Targets, Space: change.Space, Parameters: change.Parameters, ScopeId: change.ScopeId, VoxReaction: request)
            || (change.Targets ?? []).Distinct().Count() != (change.Targets ?? []).Length)
            return Result<Candidate>.Fail("invalid_vox_reaction_command");
        if (!VoxInstantRules.SupportedReaction(definition)) return Result<Candidate>.Fail("vox_reaction_requires_adapter");
        var recite = request.ElapsedSeconds is not null || request.WindowSeconds is not null || request.Correct is not null;
        if (recite && (request.ElapsedSeconds is not > 0 || request.WindowSeconds is not (> 0 and <= 10) || request.Correct is null))
            return Result<Candidate>.Fail("invalid_vox_reaction_timing");
        if (state.Table?.Paused == true) return Result<Candidate>.Fail("session_paused");
        // Num fato declarado, WindowId é só o nome do fato; não existe ataque pendente para conferir.
        var declared = definition.Activation.Trigger == VoxInstantRules.DeclaredEvent;
        var active = (state.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (active.Length != 1 || active[0].RuleVersion != CombatEngine.Version || active[0].ScopeId != change.ScopeId
            || (declared ? active[0].Pending is not null : active[0].Pending is not { Kind: "attack", VoxReactionUsed: false, TrwanieReactionUsed: false } window
                || window.Plan.Id != request.WindowId || window.ReactorId != caster || window.Plan.TargetId != caster))
            return Result<Candidate>.Fail("reaction_window_unavailable");
        var encounter = active[0];
        // Retira a janela só desta cópia de verificação; não libera trajetória, descanso,
        // efeitos anteriores ou outras decisões pendentes no estado que será confirmado.
        if (!TableRules.SafeBoundary(state with { Encounters = state.Encounters!.Select(e => e.Id == encounter.Id ? e with { Pending = null } : e).ToArray() }))
            return Result<Candidate>.Fail("combat_resolution_pending");
        if (!declared && !CombatEngine.Validate(state, new(CombatAction.React, EncounterId: encounter.Id, ActorId: caster)).IsSuccess)
            return Result<Candidate>.Fail("reaction_window_unavailable");
        if ((change.Targets ?? []).Any(id => !encounter.Participants.Any(p => p.Profile.CharacterId == id)))
            return Result<Candidate>.Fail("invalid_manifestation_target");
        var attemptId = change.Id ?? commandId.ToString("N");
        if ((state.Assets?.History ?? []).Any(h => h.EntityId == attemptId && h.Action == "VoxReactionFailed")
            || (state.Assets?.Recitations ?? []).Any(r => r.Id == attemptId))
            return Result<Candidate>.Fail("manifestation_unavailable");
        var sheet = CombatValidation.Sheet(state, caster);
        var participant = CombatValidation.Participant(state, encounter, caster);
        if (VoxHealingRules.SupportedReaction(definition))
        {
            if (change.Targets is not { Length: 1 } targets || targets[0] != caster || !VoxHealingRules.ValidTarget(state, targets))
                return Result<Candidate>.Fail("vox_reaction_self_healing_required");
            if (!CombatMath.Available(sheet, AttributeKind.Intelligence) || CombatMath.Attribute(sheet, AttributeKind.Intelligence) <= 0)
                return Result<Candidate>.Fail("vox_healing_intelligence_unavailable");
            var geometry = VoxTargetingRules.Validate(state, caster, targets, definition);
            if (!geometry.IsSuccess) return Result<Candidate>.Fail(geometry.Error!);
        }
        if (!CombatValidation.Living(sheet)
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 }
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, participant), ActionRestriction.Reaction | ActionRestriction.Body | (recite ? ActionRestriction.Speech : ActionRestriction.None))
            || participant.ReactionsUsed >= participant.Profile.ReactionCapacity)
            return Result<Candidate>.Fail("combat_reaction_unavailable");
        if (VoxRecitationRules.Pending(state, caster) is not null) return Result<Candidate>.Fail("vox_recitation_in_progress");
        var prep = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, definition, recite);
        if (!prep.IsSuccess) return Result<Candidate>.Fail(prep.Error!);
        var p = prep.Value!;
        var next = state with
        {
            Characters = state.Characters.Select(c => c.Id == caster ? c with
            {
                Sheet = sheet with { Resources = sheet.Resources! with { ActedThisRound = true, PassiveWindowRound = null } }
            } : c).ToList(),
            Encounters = state.Encounters!.Select(e => e.Id != encounter.Id ? e : e with
            {
                Pending = e.Pending is { } pending ? pending with { VoxReactionUsed = true } : null,
                Participants = e.Participants.Select(x => x.Profile.CharacterId == caster ? x with { ReactionsUsed = checked(x.ReactionsUsed + 1) } : x).ToArray()
            }).ToArray()
        };
        if (!recite) return Result<Candidate>.Success(new(next, null));
        if (request.ElapsedSeconds > request.WindowSeconds || request.Correct != true)
            return Result<Candidate>.Success(new(next, null, request.Correct != true ? "vox_reaction_incorrect" : "vox_reaction_window_exceeded"));
        return Result<Candidate>.Success(new(next, new(request.ElapsedSeconds!.Value, 1, p.Known, p.Amplified,
            p.MasteryRank, p.ExtraDice, p.AccuracyBonus, p.MagnitudeMultiplier)));
    }

    internal static Result<CampaignState> RecordFailure(CampaignState state, Guid commandId, AssetChange change, string failure)
    {
        var a = state.Assets!;
        var id = change.Id ?? commandId.ToString("N");
        return Result<CampaignState>.Success(state with
        {
            Assets = a with
            {
                History = [.. a.History ?? [], new(commandId, "VoxReactionFailed", id, state.Timeline?.Seconds ?? 0,
                change.Reason + " [" + change.VoxReaction!.WindowId + ": " + failure + "]")]
            }
        });
    }

    // Desconsidera somente a própria janela e a própria consequência para verificar a fronteira.
    // Nunca remove Pending do estado que será confirmado.
    internal static bool HealingWindowOpen(CampaignState state, ManifestationInstance instance)
    {
        if (instance.VoxReaction is not { } request || instance.VoxHealing is not { Area: false }
            || instance.Targets.Length != 1 || instance.Targets[0] != instance.CasterId || state.Table?.Paused == true)
            return false;
        var active = (state.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (active.Length != 1 || active[0].RuleVersion != CombatEngine.Version || active[0].ScopeId != instance.ActivationTrace?.ScopeId
            || active[0].Pending is not { Kind: "attack", VoxReactionUsed: true } pending
            || pending.Plan.Id != request.WindowId || pending.ReactorId != instance.CasterId || pending.Plan.TargetId != instance.CasterId)
            return false;
        return TableRules.SafeBoundary(state with { Encounters = state.Encounters!.Select(e => e.Id == active[0].Id ? e with { Pending = null } : e).ToArray() }, instance.Id);
    }

    internal static CampaignState CancelHealing(CampaignState state, Encounter encounter)
    {
        if (encounter.Pending is not { Kind: "attack" } pending || state.Assets is not { Instances: { } instances } assets) return state;
        bool Outstanding(ManifestationInstance i) => i.Status == InstanceStatus.Active && i.VoxHealing is not null
            && i.VoxReaction?.WindowId == pending.Plan.Id && i.ActivationTrace?.ScopeId == encounter.ScopeId
            && i.Effects.Any(e => ManifestationEffects.Matches(e, i.ResolutionOutcome) && !(i.AppliedEffectOrders ?? []).Contains(e.Order));
        if (!instances.Any(Outstanding)) return state;
        return state with
        {
            Assets = assets with
            {
                Instances = instances.Select(i => Outstanding(i)
            ? i with { End = state.Timeline?.Seconds ?? 0, Status = InstanceStatus.Ended } : i).ToArray()
            }
        };
    }

    internal static bool HasUnresolvedEffects(CampaignState state, string windowId) => (state.Assets?.Instances ?? []).Any(i =>
        i.VoxReaction?.WindowId == windowId && i.Status == InstanceStatus.Active && i.Effects.Any(effect =>
            ManifestationEffects.Matches(effect, i.ResolutionOutcome) && !(i.AppliedEffectOrders ?? []).Contains(effect.Order)));
}
