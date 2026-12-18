using Dualidade.Domain;

namespace Dualidade.Rules;

public static class StrahlMasterRules
{
    public const decimal EntryRange = 2;
    public static bool Perceived(CampaignState state, Encounter e, Guid reactor, Guid mover, Position3? at = null)
    {
        var owners = state.Access.Where(a => a.CharacterId == reactor && a.Control
            && state.Members.Any(m => m.UserId == a.UserId && m.Role == CampaignRole.Player)).Select(a => a.UserId).ToArray();
        var visible = state.Characters.Where(c => owners.Length == 0 || c.CampaignVisible
            || owners.Any(id => state.Grants.Any(g => g.UserId == id && g.CharacterId == c.Id)
                || state.Access.Any(a => a.UserId == id && a.CharacterId == c.Id))).Select(c => c.Id).ToArray();
        if (!visible.Contains(mover)) return false;
        if (!ArenaRules.Attached(state, e)) return true;
        if (at is not null) e = e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == mover ? p with { Profile = p.Profile with { Position = at } } : p).ToArray() };
        return PerceptionService.Scene(state, e, false, visible, [reactor]).Tokens.Any(t => t.CharacterId == mover);
    }
    public static bool Candidate(CampaignState state, Encounter e, Guid reactor, Guid mover, CombatAttack attack, Position3? at = null) =>
        attack.Strahl is not null && CombatMath.Mastery(CombatValidation.Sheet(state, reactor), attack.MasteryId) == 5
        && CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), CombatValidation.Participant(e, reactor))
        && CombatValidation.Attack(state, e, Plan("master-check", reactor, mover, attack, false, at), true).IsSuccess;
    public static ActionPlan Plan(string id, Guid reactor, Guid mover, CombatAttack attack, bool amplified, Position3? at = null) =>
        new(id, reactor, mover, attack.Id, OpportunityPosition: at, StrahlAmplified: amplified, StrahlReaction: attack.Strahl is not null);
    public static ActionPlan ResponsePlan(CampaignState state, Encounter e, PendingResolution pending, CombatAttack attack, bool amplified)
    {
        Position3? at = null;
        if (pending.Kind == "movement")
        {
            var actor = CombatValidation.Participant(e, pending.Plan.ActorId); var reactor = CombatValidation.Participant(e, pending.ReactorId);
            var t = SpatialExecution.Crossing(new(actor.Profile.CharacterId, actor.Profile.Position, new(0, 0, 0), actor.Profile.Team),
                new(reactor.Profile.CharacterId, reactor.Profile.Position, new(0, 0, 0), reactor.Profile.Team), pending.Plan.Destination!, EntryRange, true);
            if (t is not null) at = SpatialService.Lerp(actor.Profile.Position, pending.Plan.Destination!, t.Value);
        }
        return Plan(pending.Plan.Id + ":opportunity", pending.ReactorId, pending.Plan.ActorId, attack, amplified, at);
    }
}
