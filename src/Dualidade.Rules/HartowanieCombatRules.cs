using Dualidade.Domain;

namespace Dualidade.Rules;

// L05-D1: persistência e integração. A ativação por comando usa o pin aprovado no perfil;
// a autorização do usuário permanece no serviço de campanha.
public static class HartowanieCombatRules
{
    private static CampaignState Snapshot(CombatSession s) => s.State with
    {
        Encounters = (s.State.Encounters ?? []).Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray()
    };

    private static CampaignState Store(CampaignState state, string encounterId, Guid actor, HartowanieActive? active) => state with
    {
        Encounters = (state.Encounters ?? []).Select(e => e.Id != encounterId ? e : e with
        {
            Participants = e.Participants.Select(p => p.Profile.CharacterId != actor ? p : p with { Hartowanie = active }).ToArray()
        }).ToArray()
    };

    public static Result<CampaignState> Activate(CampaignState state, long revision, string encounterId, Guid actor, DefinitionPin approvedPin)
    {
        var encounter = CombatEngine.Find(state, encounterId);
        var participant = encounter?.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor);
        if (participant is null) return Result<CampaignState>.Fail("hartowanie_actor_unavailable");
        if ((participant.Profile.Mitigations ?? []).Any(m => m.Id == approvedPin.Id))
            return Result<CampaignState>.Fail("hartowanie_duplicate_protection");
        var candidate = HartowanieLifecycleRules.Activate(state, revision, encounterId, actor, approvedPin, participant.Hartowanie);
        if (!candidate.IsSuccess) return Result<CampaignState>.Fail(candidate.Error!);
        var step = candidate.Value!;
        var verified = HartowanieLifecycleRules.Revalidate(step.State, step.Active!);
        if (!verified.IsSuccess || verified.Value!.Active is null)
            return Result<CampaignState>.Fail(verified.Error ?? "hartowanie_racial_access_required");
        return Result<CampaignState>.Success(Store(step.State, encounterId, actor, step.Active));
    }

    public static Result<CampaignState> PrepareActivation(CampaignState state, Encounter encounter, CombatChange change)
    {
        if (change.ActorId is not { } actor || change != new CombatChange(CombatAction.ActivateHartowanie,
            Reason: change.Reason, EncounterId: change.EncounterId, ActorId: actor))
            return Result<CampaignState>.Fail("invalid_combat_command");
        var pin = encounter.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor)?.Profile.Hartowanie;
        return pin is null ? Result<CampaignState>.Fail("hartowanie_definition_unavailable")
            : Activate(state, state.Revision, encounter.Id, actor, pin);
    }

    // Encerramento voluntário aprovado: somente no próprio turno, sem consumo de ação.
    // Não usa Spend(Free), que marcaria Acted e fecharia a janela passiva.
    public static Result<CampaignState> PrepareDeactivation(CampaignState state, Encounter encounter, CombatChange change)
    {
        if (change.ActorId is not { } actor || change != new CombatChange(CombatAction.DeactivateHartowanie,
            Reason: change.Reason, EncounterId: change.EncounterId, ActorId: actor))
            return Result<CampaignState>.Fail("invalid_combat_command");
        if (!encounter.Started || encounter.Ended || encounter.RuleVersion != CombatEngine.Version)
            return Result<CampaignState>.Fail("encounter_unavailable");
        if (state.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
        if (encounter.Pending is not null || encounter.RoundDue || state.Timeline?.Decision is not null
            || state.Timeline?.ActiveRestId is not null || state.Arena?.Instance?.Trajectory is not null)
            return Result<CampaignState>.Fail("combat_resolution_pending");
        if (encounter.Turn?.CharacterId != actor) return Result<CampaignState>.Fail("not_your_turn");
        var participant = encounter.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor);
        if (participant is null || !CombatValidation.Living(CombatValidation.Sheet(state, actor))
            || CombatValidation.Restricted(TrwanieRules.Effective(CombatValidation.Sheet(state, actor), participant), ActionRestriction.Body))
            return Result<CampaignState>.Fail("combat_action_impossible");
        return End(state, encounter.Id, actor);
    }

    // Remoção interna sem débito; o comando público passa por PrepareDeactivation.
    public static Result<CampaignState> End(CampaignState state, string encounterId, Guid actor)
    {
        var active = CombatEngine.Find(state, encounterId)?.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor)?.Hartowanie;
        if (active is null || active.EncounterId != encounterId) return Result<CampaignState>.Fail("hartowanie_actor_unavailable");
        var result = HartowanieLifecycleRules.End(state, active, actor);
        return result.IsSuccess ? Result<CampaignState>.Success(Store(state, encounterId, actor, null)) : Result<CampaignState>.Fail(result.Error!);
    }

    // Nunca copie mitigação ativa para o perfil: selo, forma e revisão são revalidados por impacto.
    // Dano exclusivamente residual não consulta nem aplica Hartowanie.
    public static Result<MitigationPolicy[]> Mitigations(CampaignState state, Encounter encounter, Guid target, bool direct)
    {
        var participant = CombatValidation.Participant(encounter, target);
        var baseline = participant.Profile.Mitigations ?? [];
        if (!direct || participant.Hartowanie is not { } active) return Result<MitigationPolicy[]>.Success(baseline);
        if (active.ActorId != target || active.EncounterId != encounter.Id)
            return Result<MitigationPolicy[]>.Fail("hartowanie_actor_unavailable");
        var protection = HartowanieLifecycleRules.Protection(state with
        {
            Encounters = (state.Encounters ?? []).Select(e => e.Id == encounter.Id ? encounter : e).ToArray()
        }, active);
        if (!protection.IsSuccess) return protection;
        if (baseline.Any(m => m.Id == active.Binding.Definition.Id))
            return Result<MitigationPolicy[]>.Fail("hartowanie_duplicate_protection");
        return Result<MitigationPolicy[]>.Success([.. baseline, .. protection.Value!]);
    }

    internal static MitigationPolicy[] RequireMitigations(CombatSession s, Guid target, bool direct)
    {
        var result = Mitigations(s.State, s.Encounter, target, direct);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        return result.Value!;
    }

    // Não escolher prioridade entre duas manutenções do mesmo ator na mesma fronteira.
    // A regra de composição com a agenda genérica continua pendente de arbitragem.
    internal static void GuardBoundary(CombatSession s, decimal target)
    {
        foreach (var p in s.Encounter.Participants)
            if (p.Hartowanie is { } active && active.NextDueRound == s.Encounter.Round
                && (s.State.Timeline?.Effects ?? []).Any(e => e.CharacterId == p.Profile.CharacterId
                    && e.NextMaintenanceAt == target && (e.ExpiresAt is null || e.ExpiresAt > target)))
                throw new InvalidOperationException("hartowanie_boundary_requires_arbitration");
    }

    internal static void AtBoundary(CombatSession s)
    {
        foreach (var p in s.Encounter.Participants.ToArray())
        {
            if (p.Hartowanie is not { } active) continue;
            if (active.ActorId != p.Profile.CharacterId || active.EncounterId != s.Encounter.Id)
                throw new InvalidOperationException("hartowanie_actor_unavailable");
            var outcome = HartowanieLifecycleRules.AtGlobalBoundary(Snapshot(s), active);
            if (!outcome.IsSuccess) throw new InvalidOperationException(outcome.Error);
            var step = outcome.Value!;
            s.State = Store(step.State, s.Encounter.Id, active.ActorId, step.Active);
            s.Encounter = CombatEngine.Find(s.State, s.Encounter.Id)!;
            if (step.Paid > 0) s.Event("hartowanie_upkeep", active.ActorId, message: $"Manutenção: {step.Paid} Energy.");
            if (step.EndReason is not null) s.Event("hartowanie_ended", active.ActorId, message: step.EndReason);
        }
    }

    // Limpa perda comprovada, inclusive por comandos externos ao combate. Não presume
    // que evidência desconhecida ou alteração de política seja perda: o consumidor
    // deve bloquear o impacto/cobrança até arbitragem, ou o mestre encerrar a instância.
    public static CampaignState Reconcile(CampaignState state)
    {
        foreach (var encounter in state.Encounters ?? [])
            foreach (var p in encounter.Participants)
            {
                if (p.Hartowanie is not { } active) continue;
                if (encounter.Ended)
                {
                    state = Store(state, encounter.Id, p.Profile.CharacterId, null);
                    continue;
                }
                var verified = HartowanieLifecycleRules.Revalidate(state, active);
                if (verified.IsSuccess && verified.Value!.Active is null)
                    state = Store(state, encounter.Id, p.Profile.CharacterId, null);
            }
        return state;
    }
}
