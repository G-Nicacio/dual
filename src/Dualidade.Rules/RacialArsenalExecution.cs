using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialArsenalExecution
{
    public static bool Matches(CampaignState state, TimedResourceEffect effect)
    {
        var active = (state.Characters.SingleOrDefault(c => c.Id == effect.CharacterId)?.Sheet?.Resources?.Arsenal?.Active ?? [])
            .SingleOrDefault(a => a.Id == effect.RacialInstanceId);
        if (active is null || effect.Id != "racial:" + active.Id || effect.Source != active.Source || effect.ManifestationInstanceId is not null
            || effect.MaintenanceGroup is not null || effect.PropertyId is not null) return false;
        if (active.Kind != RacialCapabilityKind.Klatka) return effect.Kind == TimedEffectKind.ModifierExpiry && effect.ExpiresAt == active.ExpiresAt
            && active.ExpiresAt > active.Start && effect.PinnedPolicy is null && effect.NextMaintenanceAt is null;
        return effect.ExpiresAt is null && effect.Kind == TimedEffectKind.Maintenance && effect.NextMaintenanceAt > active.Start
            && (effect.NextMaintenanceAt - active.Start) % 10 == 0 && effect.IntervalSeconds == 10
            && effect.PinnedPolicy is { Maintenance: true, Origin: EnergyOrigin.Own, Category: EnergyCategory.Conventional } policy
            && EnergyRules.ValidatePolicy(policy).IsSuccess && EnergyRules.Manifestation(policy) == active.Definition.Id && policy.Id == effect.PolicyId;
    }
    public static Result<CampaignState> Execute(CampaignState state, Encounter encounter, CombatChange change, Guid command)
    {
        if (change.Action == CombatAction.ResolveRacialInterruption)
        {
            var valid = RacialInterruptionRules.ValidateChoice(state, encounter, change); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            var choice = new CombatSession(state, encounter, command, change.PhysicalRolls); RacialInterruptionRules.Choose(choice, change);
            return choice.Dice.Complete ? ReactionPriorityRules.AfterRacial(choice.Finish(), encounter.Id, encounter.RacialInterruption!.ActorId, command) : Result<CampaignState>.Fail("invalid_physical_rolls");
        }
        var prepared = RacialArsenalCommands.Prepare(state, encounter, change, command);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var candidate = prepared.Value!; var e = CombatEngine.Find(candidate.State, encounter.Id)!;
        var session = new CombatSession(candidate.State, e, command, change.PhysicalRolls);
        var kind = candidate.Definition.Targeting.Racial!.Kind;
        if (!change.Racial!.End && kind == RacialCapabilityKind.Hollenschrei) RacialInterruptionRules.Begin(session, change, candidate.Definition);
        else if (!change.Racial.End && kind == RacialCapabilityKind.Klatka) RacialFormationRules.Begin(session, change);
        else if (!change.Racial.End && kind == RacialCapabilityKind.Rozbicie)
        { RacialArsenalStructures.ResolveRozbicie(session, change, candidate.Definition); if (encounter.Pending is { Kind: "racial-construction" } contact) RacialContactRules.Next(session, contact); }
        else if (!change.Racial.End && kind == RacialCapabilityKind.Przeskok)
        {
            var actor = change.ActorId!.Value;
            var scene = PerceptionService.Scene(session.State, session.Encounter);
            var profile = session.State.Arena!.Instance!.Profiles.Single(p => p.CharacterId == actor);
            foreach (var hazard in RacialArsenalEffects.DestinationHazards(scene, profile, session.Participant(actor).Profile.Position))
                if (CombatValidation.Living(session.Sheet(actor))) SpatialExecution.ApplyHazard(session, actor, hazard);
            session.Event("racial_committed", actor, message: "Deslocamento instantâneo confirmado.");
        }
        else session.Event(change.Racial.End ? "racial_ended" : "racial_committed", change.ActorId, message: "Capacidade racial confirmada.");
        return session.Dice.Complete ? ReactionPriorityRules.AfterRacial(session.Finish(), encounter.Id, change.ActorId!.Value, command) : Result<CampaignState>.Fail("invalid_physical_rolls");
    }

    public static Result<CampaignState> ProcessEffect(CampaignState state, TimedResourceEffect effect, Guid command)
    {
        var sheet = state.Characters.SingleOrDefault(c => c.Id == effect.CharacterId)?.Sheet;
        var active = (sheet?.Resources?.Arsenal?.Active ?? []).SingleOrDefault(a => a.Id == effect.RacialInstanceId);
        if (active is null) return Result<CampaignState>.Success(state with
        {
            Timeline = state.Timeline! with
            { Effects = state.Timeline.Effects!.Where(e => e.Id != effect.Id).ToArray() }
        });
        var now = state.Timeline!.Seconds;
        if (active.ExpiresAt <= now) return Result<CampaignState>.Success(RacialArsenalCommands.End(state, effect.CharacterId, active.Id));
        if (effect.Kind != TimedEffectKind.Maintenance || effect.NextMaintenanceAt > now) return Result<CampaignState>.Success(state);
        if (active.Kind != RacialCapabilityKind.Klatka || effect.PinnedPolicy is not { Maintenance: true } policy
            || policy.Origin != EnergyOrigin.Own || EnergyRules.Manifestation(policy) != active.Definition.Id
            || effect.IntervalSeconds != 10 || effect.Id != "racial:" + active.Id) return Result<CampaignState>.Fail("invalid_racial_schedule");
        var paid = EnergyRules.Pay(state, sheet!, [policy], false, now);
        if (!paid.IsSuccess) return paid.Error is "insufficient_energy" or "energy_limit_exceeded"
            ? Result<CampaignState>.Success(RacialArsenalCommands.End(state, effect.CharacterId, active.Id)) : Result<CampaignState>.Fail(paid.Error!);
        return Result<CampaignState>.Success(state with
        {
            Characters = state.Characters.Select(c => c.Id == effect.CharacterId ? c with { Sheet = paid.Value!.Sheet } : c).ToList(),
            Timeline = state.Timeline with
            {
                Effects = state.Timeline.Effects!.Select(e => e.Id == effect.Id ? e with
                { NextMaintenanceAt = checked(e.NextMaintenanceAt + e.IntervalSeconds) } : e).ToArray()
            }
        });
    }
}
