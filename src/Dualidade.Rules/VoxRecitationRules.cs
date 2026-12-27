using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte B1: conjuração convencional manual, ação principal, dentro de encontro.
// Tempo real aferido pelo relógio do servidor em segmentos confirmados pelo mestre.
// Fallback manual apenas em tentativas que nunca iniciaram cronômetro.
// CJ05 troca a principal por uma unidade inteira de movimento.
// CJ-POLIFONICO admite outro Vox conhecido instantâneo, sem nova recitação.
// Mestre de Vox: bônus em uma tentativa de grau 0–3 por descanso aprovado.
// Não habilita reações recitadas, efeitos automáticos ou manutenção.
public static class VoxRecitationRules
{
    public static bool IsAction(AssetAction action) => action is AssetAction.BeginVoxRecitation
        or AssetAction.ResolveVoxRecitation or AssetAction.CancelVoxRecitation
        or AssetAction.StartVoxRecitationClock or AssetAction.PauseVoxRecitationClock;

    internal static VoxRecitation? Pending(CampaignState state, Guid caster) =>
        (state.Assets?.Recitations ?? []).SingleOrDefault(r => r.CasterId == caster);

    private static ManifestationDefinition? Definition(CampaignState state, VoxRecitation r) =>
        (state.Assets?.Scopes ?? []).Any(s => s.Id == r.ScopeId && s.End is null && s.Pins.Contains(r.Definition))
            ? (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == r.Definition.Id && d.Version == r.Definition.Version)
            : null;

    // Só a aquisição real de uma revisão publicada do nó recuperado habilita a exceção.
    // Nenhum efeito livre de texto, nome parecido ou solicitação do cliente concede o talento.
    private static bool HasItinerant(CampaignState state, SheetState sheet) =>
        ReviewedStarterTalents.HasAcquired(state, sheet, "CJ05")
        || sheet.Talents.Any(t => t.DefinitionId == "CJ05" && TalentExecutorRules.ExecutableRevisions(state).Any(n =>
            n.Id == t.DefinitionId && n.Version == t.Version && n.Cost == t.Cost && SheetCatalog.IsPublishedTalent(n)
            && !ReviewedStarterTalents.RequiresExactDefinition(n)));

    // Identidade reservada para o novo talento; a publicação/aquisição continua explícita.
    public const string PolyphonicTalentId = "CJ-POLIFONICO";

    internal static bool AllowsConcurrentCast(CampaignState state, SheetState sheet, VoxRecitation pending,
        ManifestationDefinition definition)
    {
        if (!HasItinerant(state, sheet) || definition.Id == pending.Definition.Id
            || !sheet.Talents.Any(t => t.DefinitionId == PolyphonicTalentId && TalentExecutorRules.ExecutableRevisions(state).Any(n =>
                n.Id == t.DefinitionId && n.Version == t.Version && n.Cost == t.Cost && SheetCatalog.IsPublishedTalent(n)
                && n.Prerequisites.Contains("CJ05") && n.Prerequisites.All(id => sheet.Talents.Any(a => a.DefinitionId == id))
                && n.MaxUses is null && n.RestRecharge == RechargeKind.None))) return false;
        // A exceção é de conjuração instantânea na própria janela comprometida, não de ação extra.
        return (state.Encounters ?? []).SingleOrDefault(e => e.Id == pending.EncounterId) is { Turn: { Extra: false } turn } encounter
            && turn.CharacterId == pending.CasterId && encounter.Round == pending.LastCommittedRound
            && CanContinue(state, encounter, pending);
    }

    internal static Result<decimal> PrepareMovementCost(CampaignState state, Encounter encounter, Guid actor)
    {
        if (encounter.Turn is not { Extra: false } turn || turn.CharacterId != actor)
            return Result<decimal>.Fail("vox_recitation_requires_normal_turn");
        if (state.Characters.SingleOrDefault(c => c.Id == actor)?.Sheet is not { } sheet || !HasItinerant(state, sheet))
            return Result<decimal>.Fail("vox_itinerant_talent_required");
        var participant = CombatValidation.Participant(encounter, actor);
        if (CombatValidation.Restricted(TrwanieRules.Effective(sheet, participant), ActionRestriction.Movement | ActionRestriction.Body | ActionRestriction.Speech))
            return Result<decimal>.Fail("combat_action_impossible");
        // Igual à Ascensão: uma unidade inteira da capacidade atual, inclusive se houve Dash.
        var movement = CombatMovement.Maximum(state, encounter, actor);
        return movement > 0 && CombatMovement.Remaining(state, encounter) >= movement
            ? Result<decimal>.Success(movement) : Result<decimal>.Fail("insufficient_movement");
    }

    private static bool CanContinue(CampaignState state, Encounter encounter, VoxRecitation r)
    {
        if (!encounter.Started || encounter.Ended || encounter.ScopeId != r.ScopeId || encounter.RuleVersion != CombatEngine.Version
            || encounter.Participants.SingleOrDefault(p => p.Profile.CharacterId == r.CasterId) is not { } participant
            || state.Characters.SingleOrDefault(c => c.Id == r.CasterId)?.Sheet is not { } sheet
            || !CombatValidation.Living(sheet)
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 }
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, participant), ActionRestriction.Speech
                | (r.UseMovement ? ActionRestriction.Movement | ActionRestriction.Body : r.UseMasterBonus ? ActionRestriction.Bonus : ActionRestriction.Main))
            || (r.UseMovement && !HasItinerant(state, sheet))
            || CapabilitySealRules.Blocked(state, r.CasterId, r.Definition.Id)
            || Definition(state, r) is not { } definition || !VoxInstantRules.Supported(definition)) return false;
        if (VoxCompositeRules.Supported(definition) && !VoxCompositeRules.ValidateTarget(state, r.CasterId, r.Targets, definition).IsSuccess) return false;
        if (VoxDamageRules.Supported(definition) && !VoxDamageRules.ValidateTarget(state, r.CasterId, r.Targets, definition).IsSuccess) return false;
        if (VoxConditionRules.Supported(definition) && !VoxConditionRules.ValidateTarget(state, r.CasterId, r.Targets, definition).IsSuccess) return false;
        if (VoxIntegrityRules.Supported(definition) && (!VoxIntegrityRules.ValidateTarget(state, r.Targets, r.Parameters).IsSuccess
            || !CombatMath.Available(sheet, AttributeKind.Intelligence) || CombatMath.Attribute(sheet, AttributeKind.Intelligence) <= 0)) return false;
        if (VoxHealingRules.Supported(definition) && (!VoxHealingRules.ValidTargets(state, r.Targets, definition)
            || !CombatMath.Available(sheet, AttributeKind.Intelligence))) return false;
        if (r.UseMasterBonus && (r.UseMovement || !r.TalentBonus && (!VoxRules.IsMaster(sheet) || !sheet.VoxMasterBonusUsed || definition.VoxGrade is not (>= 0 and <= 3)))) return false;
        return VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, definition, true).IsSuccess;
    }

    private static CampaignState Close(CampaignState state, Guid commandId, VoxRecitation r, string action, string reason)
    {
        var assets = state.Assets!;
        return state with
        {
            Assets = assets with
            {
                Recitations = assets.Recitations!.Where(p => p.Id != r.Id).ToArray(),
                History = [.. assets.History ?? [], new(commandId, action, r.Id, state.Timeline?.Seconds ?? 0, reason)]
            }
        };
    }

    public static CampaignState InterruptActor(CampaignState state, Guid command, Guid actor)
    {
        foreach (var recitation in (state.Assets?.Recitations ?? []).Where(r => r.CasterId == actor).ToArray())
            state = Close(state, command, recitation, "interrupted", "Interrupção explícita da recitação");
        return state;
    }
    public static CampaignState InterruptInvalid(CampaignState state, Guid commandId)
    {
        foreach (var r in state.Assets?.Recitations ?? [])
        {
            var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Id == r.EncounterId);
            if (encounter is null || !CanContinue(state, encounter, r))
                state = Close(state, commandId, r, "VoxRecitationInterrupted", "Perda de fala, ação, acesso ou encontro; progresso encerrado sem devolver ações.");
        }
        return state;
    }

    private static bool ClockWindow(CampaignState state, VoxRecitation r) => state.Table?.Paused != true
        && TableRules.SafeBoundary(state)
        && (state.Encounters ?? []).SingleOrDefault(e => e.Id == r.EncounterId) is { Started: true, Ended: false, Turn: { Extra: false } turn } encounter
        && turn.CharacterId == r.CasterId && (r.UseMovement || (r.UseMasterBonus ? !turn.BonusAvailable : !turn.MainAvailable)) && encounter.Round == r.LastCommittedRound;

    private static VoxRecitationClock Freeze(VoxRecitationClock clock, DateTimeOffset now) => clock.RunningSince is { } since
        ? clock with { ElapsedSeconds = clock.ElapsedSeconds + Math.Max(0m, (now - since).Ticks / (decimal)TimeSpan.TicksPerSecond), RunningSince = null }
        : clock;

    private static CampaignState UpdateClock(CampaignState state, VoxRecitation r, VoxRecitationClock clock)
    {
        var assets = state.Assets!;
        return state with { Assets = assets with { Recitations = assets.Recitations!.Select(p => p.Id == r.Id ? p with { Clock = clock } : p).ToArray() } };
    }

    // Chamado na confirmação transacional, nunca por timeout de transporte. A retomada é explícita.
    public static CampaignState FreezeClocksOutsideWindow(CampaignState state, DateTimeOffset now)
    {
        foreach (var r in state.Assets?.Recitations ?? [])
            if (r.Clock is { RunningSince: not null } clock && !ClockWindow(state, r))
                state = UpdateClock(state, r, Freeze(clock, now));
        return state;
    }

    // Uma ação comprometida por rodada global; turno extra não acrescenta segundos nem compromisso.
    internal static void CommitRound(CombatSession s, Guid actor, bool extra)
    {
        if (extra || Pending(s.State, actor) is not { } r || r.EncounterId != s.Encounter.Id
            || r.LastCommittedRound >= s.Encounter.Round) return;
        var movement = r.UseMovement ? PrepareMovementCost(s.State, s.Encounter, actor) : Result<decimal>.Success(0m);
        if (!CanContinue(s.State, s.Encounter, r) || !movement.IsSuccess
            || !CombatValidation.Cost(s.Encounter.Turn!, s.Participant(actor), r.UseMovement ? CombatCost.Free : r.UseMasterBonus ? CombatCost.Bonus : CombatCost.Main).IsSuccess
            || r.LastCommittedRound != s.Encounter.Round - 1)
        {
            s.State = Close(s.State, s.CommandId, r, "VoxRecitationInterrupted", "Rodada sem compromisso válido; progresso encerrado.");
            return;
        }
        s.Spend(r.UseMovement ? CombatCost.Free : r.UseMasterBonus ? CombatCost.Bonus : CombatCost.Main);
        if (r.UseMovement)
        {
            var turn = s.Encounter.Turn!;
            s.Encounter = s.Encounter with { Turn = turn with { ImpactOpening = null, MovementSpent = checked(turn.MovementSpent + movement.Value) } };
        }
        var next = r with { LastCommittedRound = s.Encounter.Round, CommittedActions = checked(r.CommittedActions + 1) };
        var a = s.State.Assets!;
        s.State = s.State with { Assets = a with { Recitations = a.Recitations!.Select(p => p.Id == r.Id ? next : p).ToArray() } };
    }

    internal static Result<CampaignState> Apply(CampaignState state, Guid commandId, AssetChange change,
        Func<CampaignState, AssetChange, VoxRecitationTrace, Result<CampaignState>> activate, DateTimeOffset? now)
    {
        if (commandId == Guid.Empty || change.CharacterId is not { } caster || !AssetCatalogRules.Text(change.Id, 100))
            return Result<CampaignState>.Fail("invalid_vox_recitation_command");
        if (state.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
        if (!TableRules.SafeBoundary(state)) return Result<CampaignState>.Fail("combat_resolution_pending");
        var assets = state.Assets;
        var active = (state.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (assets is null || active.Length != 1) return Result<CampaignState>.Fail("vox_recitation_requires_encounter");
        var encounter = active[0];
        if (change.Action == AssetAction.BeginVoxRecitation)
        {
            if (change != new AssetChange(change.Action, Id: change.Id, Reason: change.Reason, CharacterId: caster,
                DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion, Targets: change.Targets,
                Space: change.Space, Parameters: change.Parameters, ScopeId: change.ScopeId, VoxUseMovement: change.VoxUseMovement, VoxUseMasterBonus: change.VoxUseMasterBonus))
                return Result<CampaignState>.Fail("invalid_vox_recitation_command");
            if (Pending(state, caster) is not null || (assets.Recitations ?? []).Any(r => r.Id == change.Id)
                || (assets.Instances ?? []).Any(i => i.Id == change.Id) || (assets.History ?? []).Any(h => h.EntityId == change.Id && h.Action == nameof(AssetAction.BeginVoxRecitation)))
                return Result<CampaignState>.Fail("vox_recitation_in_progress");
            if (encounter.Turn is not { Extra: false } || encounter.ScopeId != change.ScopeId || change.DefinitionId is null || change.DefinitionVersion is null)
                return Result<CampaignState>.Fail("vox_recitation_requires_normal_turn");
            var r = new VoxRecitation(change.Id!, caster, new(change.DefinitionId, change.DefinitionVersion), change.ScopeId!, encounter.Id,
                encounter.Round, encounter.Round, 1, change.Targets ?? [], change.Space, change.Parameters, UseMovement: change.VoxUseMovement, UseMasterBonus: change.VoxUseMasterBonus);
            if (Definition(state, r) is not { } definition) return Result<CampaignState>.Fail("vox_definition_unavailable");
            if (state.Characters.SingleOrDefault(c => c.Id == caster)?.Sheet is null) return Result<CampaignState>.Fail("sheet_not_initialized");
            var candidate = VoxInstantRules.PrepareAction(state, commandId, change with { Action = AssetAction.CastKnownVox, VoxUseMovement = false }, definition, recite: true, useMovement: r.UseMovement);
            if (!candidate.IsSuccess) return candidate;
            r = r with { TalentBonus = r.UseMasterBonus && candidate.Value!.Characters.Single(c => c.Id == caster).Sheet!.VoxMasterBonusUsed == state.Characters.Single(c => c.Id == caster).Sheet!.VoxMasterBonusUsed };
            return Result<CampaignState>.Success(candidate.Value! with
            {
                Assets = assets with
                {
                    Recitations = [.. assets.Recitations ?? [], r],
                    History = [.. assets.History ?? [], new(commandId, change.Action.ToString(), r.Id, state.Timeline?.Seconds ?? 0, change.Reason!)]
                }
            });
        }
        if (Pending(state, caster) is not { } pending || pending.Id != change.Id || pending.EncounterId != encounter.Id)
            return Result<CampaignState>.Fail("vox_recitation_unavailable");
        if (change.Action is AssetAction.StartVoxRecitationClock or AssetAction.PauseVoxRecitationClock)
        {
            if (change != new AssetChange(change.Action, Id: change.Id, Reason: change.Reason, CharacterId: caster) || now is null)
                return Result<CampaignState>.Fail("invalid_vox_clock_command");
            if (!CanContinue(state, encounter, pending) || !ClockWindow(state, pending))
                return Result<CampaignState>.Fail("vox_clock_window_unavailable");
            var clock = pending.Clock ?? new VoxRecitationClock(0);
            if (change.Action == AssetAction.StartVoxRecitationClock)
            {
                if (clock.RunningSince is not null) return Result<CampaignState>.Fail("vox_clock_already_running");
                return Result<CampaignState>.Success(UpdateClock(state, pending, clock with { RunningSince = now }));
            }
            if (clock.RunningSince is null) return Result<CampaignState>.Fail("vox_clock_not_running");
            return Result<CampaignState>.Success(UpdateClock(state, pending, Freeze(clock, now.Value)));
        }
        if (change.Action == AssetAction.CancelVoxRecitation)
        {
            if (change != new AssetChange(change.Action, Id: change.Id, Reason: change.Reason, CharacterId: caster))
                return Result<CampaignState>.Fail("invalid_vox_recitation_command");
            return Result<CampaignState>.Success(Close(state, commandId, pending, change.Action.ToString(), change.Reason!));
        }
        if (change != new AssetChange(change.Action, Id: change.Id, Reason: change.Reason, CharacterId: caster,
            Amount: change.Amount, ManualAcknowledgement: change.ManualAcknowledgement) || change.Amount < 0)
            return Result<CampaignState>.Fail("invalid_vox_recitation_command");
        if (!CanContinue(state, encounter, pending)) return Result<CampaignState>.Fail("vox_recitation_interrupted");
        if (encounter.Turn is not { Extra: false } turn || turn.CharacterId != caster || (!pending.UseMovement && (pending.UseMasterBonus ? turn.BonusAvailable : turn.MainAvailable)) || pending.LastCommittedRound != encounter.Round)
            return Result<CampaignState>.Fail("vox_recitation_requires_normal_turn");
        if (pending.Clock?.RunningSince is not null) return Result<CampaignState>.Fail("vox_clock_pause_required");
        if (pending.Clock is not null && change.Amount != 0) return Result<CampaignState>.Fail("vox_clock_manual_override_forbidden");
        var elapsed = pending.Clock?.ElapsedSeconds ?? change.Amount;
        if (elapsed <= 0) return Result<CampaignState>.Fail("invalid_vox_recitation_command");
        // Erro perde tentativa mesmo antes de completar o texto; sucesso exige ações suficientes.
        if (!change.ManualAcknowledgement)
            return Result<CampaignState>.Success(Close(state, commandId, pending, "VoxRecitationFailed", change.Reason!));
        if (decimal.Ceiling(elapsed / 10m) > pending.CommittedActions)
            return Result<CampaignState>.Fail("vox_recitation_rounds_insufficient");
        var d = Definition(state, pending)!;
        var sheet = state.Characters.Single(c => c.Id == caster).Sheet!;
        var prep = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, d, true, state).Value!;
        var trace = new VoxRecitationTrace(elapsed, pending.CommittedActions, prep.Known, prep.Amplified,
            prep.MasteryRank, prep.ExtraDice, prep.AccuracyBonus, prep.MagnitudeMultiplier, pending.UseMovement, pending.UseMasterBonus);
        var completed = Close(state, commandId, pending, "VoxRecitationCompleted", change.Reason!);
        var activation = new AssetChange(AssetAction.CastKnownVox, Id: pending.Id, Reason: change.Reason, CharacterId: caster,
            DefinitionId: d.Id, DefinitionVersion: d.Version, Targets: pending.Targets, Space: pending.Space,
            Parameters: pending.Parameters, ScopeId: pending.ScopeId);
        // O adaptador interno cobra uma vez e não cobra outra ação. Se o pagamento falhar,
        // não há efeito: a tentativa fica encerrada, sem débito nem devolução da ação.
        var payment = VoxInstantRules.PreparePayment(state, sheet, d, state.Timeline?.Seconds ?? 0);
        if (!payment.IsSuccess)
            return Result<CampaignState>.Success(Close(state, commandId, pending, "VoxRecitationPaymentFailed", change.Reason! + " [" + payment.Error + "]"));
        return activate(completed, activation, trace);
    }
}
