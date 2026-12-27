using Dualidade.Domain;
namespace Dualidade.Rules;

// Uma escolha persistente por participante, ordenada pelo encontro, sem timeout/ordem de request.
public static class ReactionPriorityRules
{
    private static bool Supported(PendingResolution p) => p.Kind is "attack" or "reflected-attack" or "maneuver" or StrahlSalvoWindowRules.Kind or StrahlVariantWindowRules.Kind;
    private static CampaignState Store(CampaignState s, Encounter e) => s with { Encounters = s.Encounters!.Select(n => n.Id == e.Id ? e : n).ToArray() };
    private static CombatChange Decline(PendingResolution p, Guid actor, string encounter) => new(CombatAction.React, EncounterId: encounter, ActorId: actor,
        SalvoWindowId: p.Kind == StrahlSalvoWindowRules.Kind ? p.Plan.Id : null, VariantWindowId: p.Kind == StrahlVariantWindowRules.Kind ? p.Plan.Id : null);
    private static bool EventAvailable(CampaignState state, Encounter e, PendingResolution p) => p.Kind switch
    {
        "attack" => CombatValidation.Attack(state, e, p.Plan, p.Plan.Counter || p.Plan.OpportunityPosition is not null || p.Plan.Interruption,
            ignoreRange: (p.PrimaryRacial ?? p.RacialResponse) is { Kind: RacialCapabilityKind.Przeskok, Evaded: true }).IsSuccess,
        "maneuver" => CombatManeuvers.Validate(state, e, CombatManeuvers.Command(p.Plan)).IsSuccess,
        _ => true // Janelas pagas/especiais conservam sua revalidação própria.
    };
    private static Result<CampaignState> Invalidate(CampaignState state, Encounter e, Guid command)
    {
        var pending = e.Pending!;
        state = VoxReactionRules.CancelHealing(state, e);
        var session = new CombatSession(state, e with { Pending = null }, command, null);
        if (ArenaRules.Attached(state, e) && state.Arena!.Instance!.Trajectory?.ActorId == pending.Plan.ActorId)
            SpatialExecution.Interrupt(session, pending.Plan.ActorId);
        session.Event("reaction_priority_event_invalidated", pending.Plan.ActorId, message: "Acontecimento inválido antes do compromisso; nenhuma cobrança nova.");
        return Result<CampaignState>.Success(session.Finish());
    }
    private static bool EligibleThird(CampaignState state, Encounter e, PendingResolution p, Guid id)
    {
        if (p.PrimaryRacial is { Kind: RacialCapabilityKind.Przeskok, Evaded: true }) return false;
        var actor = e.Participants.Single(n => n.Profile.CharacterId == id);
        if (!CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), actor)) return false;
        var probe = p with { Priority = null, RacialResponse = null, VoxReactionUsed = false, TrwanieReactionUsed = false };
        var pe = e with { Pending = probe }; var ps = Store(state, pe);
        if (p.Kind == "attack" && (ConventionalMasteryRules.CanRespond(ps, pe, id) || GuardTalents.CanGuard(state, e, id))) return true;
        foreach (var pin in actor.Profile.RacialCapabilities ?? [])
        {
            var bound = RacialCapabilityRules.Bind(ps, pe, id, pin);
            if (!bound.IsSuccess || bound.Value!.Targeting.Racial!.Kind is not (RacialCapabilityKind.Hollenschrei or RacialCapabilityKind.Bastion or RacialCapabilityKind.Kotwica)) continue;
            if (bound.Value.Targeting.Racial.Kind == RacialCapabilityKind.Hollenschrei && (id == p.Plan.ActorId
                || CombatMath.Distance(actor.Profile.Position, e.Participants.Single(n => n.Profile.CharacterId == p.Plan.ActorId).Profile.Position) > (CombatMath.Mastery(CombatValidation.Sheet(state, id), bound.Value.Access.MasteryId) >= 4 ? 12 : 8)
                || bound.Value.Targeting.LineOfEffect && !SpatialCombat.LineOfEffect(state, e, id, p.Plan.ActorId))) continue;
            if (RacialArsenalCommands.Prepare(ps, pe, new(CombatAction.UseRacialCapability, ActorId: id, Racial: new(pin)), Guid.Empty).IsSuccess) return true;
        }
        return false;
    }
    public static bool HasThird(CampaignState state, Encounter e, PendingResolution p) => Supported(p) && e.Order.Any(id => id != p.ReactorId && EligibleThird(state, e, p, id));
    public static void Open(CombatSession s)
    {
        if (s.Encounter.Pending is not { } p || !Supported(p) || p.Priority is not null || p.PriorityCompleted || p.RacialResponse is not null || s.Encounter.RacialInterruption is not null) return;
        var primary = p.ReactorId;
        // Quem não pode se defender deste golpe não é perguntado; os outros continuam com a vez deles.
        var order = s.Encounter.Order.Where(id => id == primary ? !p.Plan.Unanswered : EligibleThird(s.State, s.Encounter, p, id)).ToArray();
        if (order.Length <= (p.Plan.Unanswered ? 0 : 1)) return;
        s.Encounter = s.Encounter with { Pending = p with { ReactorId = order[0], Priority = new(primary, order) } };
    }
    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        if (e.Pending is not { Priority: { } priority } p || c.ActorId != p.ReactorId) return Result<bool>.Fail("reaction_priority_unavailable");
        if (c.ActorId != priority.PrimaryReactorId)
            return (c.SalvoWindowId is null || p.Kind == StrahlSalvoWindowRules.Kind && c.SalvoWindowId == p.Plan.Id)
                && (c.VariantWindowId is null || p.Kind == StrahlVariantWindowRules.Kind && c.VariantWindowId == p.Plan.Id)
                && c == new CombatChange(CombatAction.React, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: c.ActorId, PhysicalRolls: c.PhysicalRolls, SalvoWindowId: c.SalvoWindowId, VariantWindowId: c.VariantWindowId)
                ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_priority_response");
        var virtualPending = p with { Priority = null, ReactorId = priority.PrimaryReactorId, RacialResponse = p.PrimaryRacial ?? p.RacialResponse };
        return CombatEngine.Validate(Store(state, e with { Pending = virtualPending }), c);
    }
    public static Result<CampaignState> Respond(CampaignState state, Encounter e, Guid command, CombatChange c)
    {
        var valid = Validate(state, e, c); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        var p = e.Pending!; var priority = p.Priority!;
        if (c.ActorId == priority.PrimaryReactorId) priority = priority with { PrimaryResponse = c with { PhysicalRolls = null } };
        return Advance(Store(state, e with { Pending = p with { Priority = priority } }), e.Id, command, c.PhysicalRolls);
    }
    public static Result<CampaignState> AfterRacial(CampaignState state, string encounter, Guid actor, Guid command)
    {
        var e = CombatEngine.Find(state, encounter)!;
        if (e.Pending is not { Priority: { } priority } p || e.RacialInterruption is not null) return Result<CampaignState>.Success(state);
        if (p.ReactorId != actor) return Result<CampaignState>.Success(state);
        if (p.RacialResponse is { Kind: RacialCapabilityKind.Bastion } shield) p = p with { Bastion = shield, RacialResponse = null };
        else if (p.RacialResponse is { } response) p = p with { PrimaryRacial = response, RacialResponse = null };
        // Conservar a confirmação defensiva original depois da reação racial. Não
        // resolver Strahl no mesmo comando já registrado pelo compromisso racial.
        if (actor == priority.PrimaryReactorId) return Result<CampaignState>.Success(Store(state, e with { Pending = p }));
        return Advance(Store(state, e with { Pending = p with { Priority = priority } }), e.Id, command, null);
    }
    // O guardião já respondeu; o alvo não escolhe mais defesa, e os outros terceiros ainda têm a vez deles.
    internal static Result<CampaignState> AfterGuard(CombatSession s, Guid actor)
    {
        var state = s.State with { Encounters = s.State.Encounters!.Select(n => n.Id == s.Encounter.Id ? s.Encounter with { RandomCursor = s.Dice.Cursor } : n).ToArray() };
        return s.Encounter.Pending!.Priority is null ? Result<CampaignState>.Success(s.Finish()) : Advance(state, s.Encounter.Id, s.CommandId, null);
    }
    private static Result<CampaignState> Advance(CampaignState state, string id, Guid command, DiceRoll[]? physical)
    {
        var e = CombatEngine.Find(state, id)!; var p = e.Pending!; var priority = p.Priority!;
        if (!EventAvailable(state, e, p)) return Invalidate(state, e, command);
        var index = priority.Index + 1;
        while (index < priority.Order.Length)
        {
            var actor = priority.Order[index];
            if (actor == priority.PrimaryReactorId || EligibleThird(state, e, p, actor))
            {
                var session = new CombatSession(state, e with { Pending = p with { ReactorId = actor, Priority = priority with { Index = index } } }, command, physical);
                session.Event("reaction_priority_advanced", actor, message: "Próxima resposta elegível pela iniciativa vigente.");
                return session.Dice.Complete ? Result<CampaignState>.Success(session.Finish()) : Result<CampaignState>.Fail("physical_rolls_require_final_priority");
            }
            index++;
        }
        var pending = p with { ReactorId = priority.PrimaryReactorId, Priority = null, PriorityCompleted = true, RacialResponse = p.PrimaryRacial ?? p.RacialResponse };
        e = e with { Pending = pending }; state = Store(state, e);
        var response = priority.PrimaryResponse ?? Decline(p, priority.PrimaryReactorId, e.Id);
        response = response with { PhysicalRolls = physical, EncounterId = e.Id };
        var valid = CombatEngine.Validate(state, response);
        if (!valid.IsSuccess && (response.Defense != DefenseChoice.None || response.CyberId is not null))
        { response = response with { Defense = DefenseChoice.None, AttackId = null, CyberId = null, CyberEnergy = false, Destination = null, UseTalent = false }; valid = CombatEngine.Validate(state, response); }
        if (!valid.IsSuccess) return Invalidate(state, e, command);
        return CombatEngine.Apply(state, command, response);
    }
    public static Result<CampaignState> Reconcile(CampaignState state, Guid command)
    {
        foreach (var e in state.Encounters ?? [])
        {
            if (e.Pending is not { Priority: { } priority } p || e.RacialInterruption is not null) continue;
            if (!EventAvailable(state, e, p)) return Invalidate(state, e, command);
            if (p.ReactorId == priority.PrimaryReactorId)
            {
                if ((p.VoxReactionUsed || p.TrwanieReactionUsed) && !VoxReactionRules.HasUnresolvedEffects(state, p.Plan.Id)) return AfterRacial(state, e.Id, p.ReactorId, command);
            }
            else if (!EligibleThird(state, e, p, p.ReactorId)) return Advance(state, e.Id, command, null);
        }
        return Result<CampaignState>.Success(state);
    }
}
