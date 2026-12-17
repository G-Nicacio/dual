using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte B1: conjuração convencional manual, ação principal, dentro de encontro.
// Tempo real informado pelo mestre (fallback), não derivado de segundos de campanha.
// Não habilita reações recitadas, talentos, efeitos automáticos ou manutenção.
public static class VoxRecitationRules
{
    public static bool IsAction(AssetAction action) => action is AssetAction.BeginVoxRecitation
        or AssetAction.ResolveVoxRecitation or AssetAction.CancelVoxRecitation;

    internal static VoxRecitation? Pending(CampaignState state, Guid caster) =>
        (state.Assets?.Recitations ?? []).SingleOrDefault(r => r.CasterId == caster);

    private static ManifestationDefinition? Definition(CampaignState state, VoxRecitation r) =>
        (state.Assets?.Scopes ?? []).Any(s => s.Id == r.ScopeId && s.End is null && s.Pins.Contains(r.Definition))
            ? (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == r.Definition.Id && d.Version == r.Definition.Version)
            : null;

    private static bool CanContinue(CampaignState state, Encounter encounter, VoxRecitation r)
    {
        if (!encounter.Started || encounter.Ended || encounter.ScopeId != r.ScopeId || encounter.RuleVersion != CombatEngine.Version
            || encounter.Participants.SingleOrDefault(p => p.Profile.CharacterId == r.CasterId) is not { } participant
            || state.Characters.SingleOrDefault(c => c.Id == r.CasterId)?.Sheet is not { } sheet
            || !CombatValidation.Living(sheet) || sheet.Resources?.Health?.Frozen != false
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 }
            || CombatValidation.Restricted(participant, ActionRestriction.Main | ActionRestriction.Speech)
            || Definition(state, r) is not { } definition || !VoxInstantRules.Supported(definition)) return false;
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

    // Uma principal por rodada global; turno extra não acrescenta segundos nem ação de recitação.
    internal static void CommitRound(CombatSession s, Guid actor, bool extra)
    {
        if (extra || Pending(s.State, actor) is not { } r || r.EncounterId != s.Encounter.Id
            || r.LastCommittedRound >= s.Encounter.Round) return;
        if (!CanContinue(s.State, s.Encounter, r)
            || !CombatValidation.Cost(s.Encounter.Turn!, s.Participant(actor), CombatCost.Main).IsSuccess
            || r.LastCommittedRound != s.Encounter.Round - 1)
        {
            s.State = Close(s.State, s.CommandId, r, "VoxRecitationInterrupted", "Rodada sem compromisso válido; progresso encerrado.");
            return;
        }
        s.Spend(CombatCost.Main);
        var next = r with { LastCommittedRound = s.Encounter.Round, CommittedActions = checked(r.CommittedActions + 1) };
        var a = s.State.Assets!;
        s.State = s.State with { Assets = a with { Recitations = a.Recitations!.Select(p => p.Id == r.Id ? next : p).ToArray() } };
    }

    internal static Result<CampaignState> Apply(CampaignState state, Guid commandId, AssetChange change,
        Func<CampaignState, AssetChange, VoxRecitationTrace, Result<CampaignState>> activate)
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
                Space: change.Space, Parameters: change.Parameters, ScopeId: change.ScopeId))
                return Result<CampaignState>.Fail("invalid_vox_recitation_command");
            if (Pending(state, caster) is not null || (assets.Recitations ?? []).Any(r => r.Id == change.Id)
                || (assets.Instances ?? []).Any(i => i.Id == change.Id) || (assets.History ?? []).Any(h => h.EntityId == change.Id && h.Action == nameof(AssetAction.BeginVoxRecitation)))
                return Result<CampaignState>.Fail("vox_recitation_in_progress");
            if (encounter.Turn is not { Extra: false } || encounter.ScopeId != change.ScopeId || change.DefinitionId is null || change.DefinitionVersion is null)
                return Result<CampaignState>.Fail("vox_recitation_requires_normal_turn");
            var r = new VoxRecitation(change.Id!, caster, new(change.DefinitionId, change.DefinitionVersion), change.ScopeId!, encounter.Id,
                encounter.Round, encounter.Round, 1, change.Targets ?? [], change.Space, change.Parameters);
            if (Definition(state, r) is not { } definition) return Result<CampaignState>.Fail("vox_definition_unavailable");
            if (state.Characters.SingleOrDefault(c => c.Id == caster)?.Sheet is null) return Result<CampaignState>.Fail("sheet_not_initialized");
            var candidate = VoxInstantRules.PrepareAction(state, commandId, change with { Action = AssetAction.CastKnownVox }, definition, recite: true);
            if (!candidate.IsSuccess) return candidate;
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
        if (change.Action == AssetAction.CancelVoxRecitation)
        {
            if (change != new AssetChange(change.Action, Id: change.Id, Reason: change.Reason, CharacterId: caster))
                return Result<CampaignState>.Fail("invalid_vox_recitation_command");
            return Result<CampaignState>.Success(Close(state, commandId, pending, change.Action.ToString(), change.Reason!));
        }
        if (change != new AssetChange(change.Action, Id: change.Id, Reason: change.Reason, CharacterId: caster,
            Amount: change.Amount, ManualAcknowledgement: change.ManualAcknowledgement) || change.Amount <= 0)
            return Result<CampaignState>.Fail("invalid_vox_recitation_command");
        if (!CanContinue(state, encounter, pending)) return Result<CampaignState>.Fail("vox_recitation_interrupted");
        if (encounter.Turn is not { Extra: false } turn || turn.CharacterId != caster || turn.MainAvailable || pending.LastCommittedRound != encounter.Round)
            return Result<CampaignState>.Fail("vox_recitation_requires_normal_turn");
        // Erro perde tentativa mesmo antes de completar o texto; sucesso exige ações suficientes.
        if (!change.ManualAcknowledgement)
            return Result<CampaignState>.Success(Close(state, commandId, pending, "VoxRecitationFailed", change.Reason!));
        if (decimal.Ceiling(change.Amount / 10m) > pending.CommittedActions)
            return Result<CampaignState>.Fail("vox_recitation_rounds_insufficient");
        var d = Definition(state, pending)!;
        var sheet = state.Characters.Single(c => c.Id == caster).Sheet!;
        var prep = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, d, true).Value!;
        var trace = new VoxRecitationTrace(change.Amount, pending.CommittedActions, prep.Known, prep.Amplified,
            prep.MasteryRank, prep.ExtraDice, prep.AccuracyBonus, prep.MagnitudeMultiplier);
        var completed = Close(state, commandId, pending, "VoxRecitationCompleted", change.Reason!);
        var activation = new AssetChange(AssetAction.CastKnownVox, Id: pending.Id, Reason: change.Reason, CharacterId: caster,
            DefinitionId: d.Id, DefinitionVersion: d.Version, Targets: pending.Targets, Space: pending.Space,
            Parameters: pending.Parameters, ScopeId: pending.ScopeId);
        // O adaptador interno cobra uma vez e não cobra outra ação. Se o pagamento falhar,
        // não há efeito: a tentativa fica encerrada, sem débito nem devolução da ação.
        var payment = VoxInstantRules.PreparePayment(sheet, d, state.Timeline?.Seconds ?? 0);
        if (!payment.IsSuccess)
            return Result<CampaignState>.Success(Close(state, commandId, pending, "VoxRecitationPaymentFailed", change.Reason! + " [" + payment.Error + "]"));
        return activate(completed, activation, trace);
    }
}
