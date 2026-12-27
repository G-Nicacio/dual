using Dualidade.Domain;

namespace Dualidade.Rules;

// A decisão nasce depois dos ticks e do débito de Ascensão da rodada.
// Enquanto estiver aberta, nenhum pagamento do par é publicado. A retomada
// passa diretamente pelas manutenções, nunca pelos ticks já confirmados.
public static class DivineMaintenanceBoundary
{
    private static CampaignState Snapshot(CombatSession s) => s.State with
    { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() };

    private static void Load(CombatSession s, CampaignState state)
    { s.State = state; s.Encounter = CombatEngine.Find(state, s.Encounter.Id)!; }

    private static bool Due(Encounter e, Participant p) => p.Hartowanie?.NextDueRound == e.Round
        && p.Trwanie is { } t && t.NextDueRound == e.Round && e.Round < t.ExpiryRound;

    private static Result<DivineMaintenanceOffer> Offer(CampaignState state, Encounter e, Participant p)
    {
        if (!Due(e, p) || p.Hartowanie is not { } h || p.Trwanie is not { } t
            || !e.RoundDue || e.Turn is not null || e.Pending is not null || e.RoundTargetTime is not { } target
            || state.Timeline is not { Decision: null, ActiveRestId: null } timeline || timeline.Seconds != target
            || state.Arena?.Instance?.Trajectory is not null || state.Table?.Paused == true
            || h.ActorId != p.Profile.CharacterId || t.ActorId != h.ActorId || h.EncounterId != e.Id || t.EncounterId != e.Id)
            return Result<DivineMaintenanceOffer>.Fail("divine_maintenance_unavailable");
        var verified = HartowanieLifecycleRules.Revalidate(state, h);
        if (!verified.IsSuccess || verified.Value!.Active is null) return Result<DivineMaintenanceOffer>.Fail(verified.Error ?? "divine_maintenance_unavailable");
        var binding = TrwanieCombatRules.Bind(state, e, t.ActorId, t.Binding.Definition);
        if (!binding.IsSuccess || binding.Value != t.Binding || p.Profile.Trwanie != t.Binding.Definition || p.Profile.Hartowanie != h.Binding.Definition)
            return Result<DivineMaintenanceOffer>.Fail("divine_maintenance_unavailable");
        var sheet = CombatValidation.Sheet(state, h.ActorId);
        return DivineMaintenanceRules.Preview(state, sheet, h.Binding.Maintenance, TrwanieCombatRules.ContextPolicy(sheet, p, t.Binding.Maintenance), timeline.Seconds);
    }

    public static Result<bool> ValidateChoice(CampaignState state, Encounter e, CombatChange c)
    {
        if (e.DivineMaintenance is not { } d || c.ActorId != d.ActorId || c.DivineMaintenanceId != d.Id || d.Round != e.Round
            || c.DivineMaintenancePriority is not { } priority || c != new CombatChange(CombatAction.ChooseDivineMaintenance,
                Reason: c.Reason, EncounterId: c.EncounterId, ActorId: c.ActorId, DivineMaintenanceId: c.DivineMaintenanceId, DivineMaintenancePriority: priority))
            return Result<bool>.Fail("divine_maintenance_unavailable");
        var p = e.Participants.SingleOrDefault(p => p.Profile.CharacterId == d.ActorId);
        if (p is null) return Result<bool>.Fail("divine_maintenance_unavailable");
        var offer = Offer(state, e, p);
        if (!offer.IsSuccess || offer.Value != d.Offer || !d.Offer.RequiresChoice
            || !(priority == DivineMaintenancePriority.Hartowanie && d.Offer.CanKeepHartowanie || priority == DivineMaintenancePriority.Trwanie && d.Offer.CanKeepTrwanie))
            return Result<bool>.Fail("divine_maintenance_unavailable");
        return Result<bool>.Success(true);
    }

    internal static bool Process(CombatSession s)
    {
        if (s.Encounter.DivineMaintenance is not null) throw new InvalidOperationException("divine_maintenance_choice_required");
        if (!s.Encounter.Participants.Any(p => Due(s.Encounter, p))) return true;
        var reconciled = TrwanieCombatRules.Reconcile(HartowanieCombatRules.Reconcile(Snapshot(s)));
        if (!reconciled.IsSuccess) throw new InvalidOperationException(reconciled.Error);
        Load(s, reconciled.Value!);
        foreach (var actor in s.Encounter.Participants.Select(p => p.Profile.CharacterId).ToArray())
        {
            var p = s.Encounter.Participants.Single(p => p.Profile.CharacterId == actor);
            if (!Due(s.Encounter, p)) continue;
            var offer = Offer(Snapshot(s), s.Encounter, p);
            if (!offer.IsSuccess) throw new InvalidOperationException(offer.Error);
            if (offer.Value!.RequiresChoice)
            {
                s.Encounter = s.Encounter with { DivineMaintenance = new(s.CommandId.ToString("N") + ":" + actor.ToString("N"), actor, s.Encounter.Round, offer.Value!) };
                return false;
            }
            Settle(s, p, null);
        }
        return true;
    }

    internal static void Choose(CombatSession s, CombatChange c)
    {
        s.Require(ValidateChoice(Snapshot(s), s.Encounter, c));
        var p = s.Encounter.Participants.Single(p => p.Profile.CharacterId == c.ActorId);
        s.Encounter = s.Encounter with { DivineMaintenance = null };
        Settle(s, p, c.DivineMaintenancePriority);
    }

    private static void Settle(CombatSession s, Participant p, DivineMaintenancePriority? priority)
    {
        var h = p.Hartowanie!; var t = p.Trwanie!; var actor = h.ActorId; var sheet = s.Sheet(actor);
        var result = DivineMaintenanceRules.Prepare(Snapshot(s), sheet, h.Binding.Maintenance, TrwanieCombatRules.ContextPolicy(sheet, p, t.Binding.Maintenance), s.Time, priority);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        var paid = result.Value!;
        s.SetSheet(actor, paid.Sheet);
        s.SetParticipant(actor, current => current with
        {
            Hartowanie = paid.KeepHartowanie ? h with { NextDueRound = checked(h.NextDueRound + 1) } : null,
            Trwanie = paid.KeepTrwanie ? t with { NextDueRound = checked(t.NextDueRound + 1) } : t
        });
        if (!paid.KeepTrwanie)
        {
            var ended = TrwanieCombatRules.End(Snapshot(s), s.Encounter, actor, "trwanie_maintenance_failed", boundary: true);
            if (!ended.IsSuccess) throw new InvalidOperationException(ended.Error);
            Load(s, ended.Value!);
        }
        s.Event(paid.KeepHartowanie ? "hartowanie_upkeep" : "hartowanie_ended", actor,
            message: paid.KeepHartowanie ? $"Manutenção: {paid.HartowaniePaid} Energy." : "hartowanie_maintenance_priority");
        s.Event(paid.KeepTrwanie ? "trwanie_upkeep" : "trwanie_ended", actor,
            message: paid.KeepTrwanie ? $"Manutenção: {paid.TrwaniePaid} Energy." : "trwanie_maintenance_priority");
    }
}
