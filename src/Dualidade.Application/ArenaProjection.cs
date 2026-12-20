using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class ArenaProjection
{
    public static Guid[] NavigationKnowledge(CampaignState s, Guid actor) => s.Characters.Where(c => AccessPolicy.CanControl(s, actor, c.Id)).Select(c => c.Id).ToArray();
    public static long Revision(CampaignState s, Guid actor) => AccessPolicy.IsGameMaster(s, actor) ? s.Revision : (s.Arena?.Revisions ?? []).FirstOrDefault(r => r.ActorId == actor)?.Revision ?? 0;
    public static SpatialScene Scene(CampaignState s, Guid actor)
    {
        var e = CombatEngine.Find(s, s.Arena!.Instance!.EncounterId)!;
        return PerceptionService.Scene(s, e, AccessPolicy.IsGameMaster(s, actor), s.Characters.Where(c => AccessPolicy.CanView(s, actor, c)).Select(c => c.Id).ToArray(),
            s.Characters.Where(c => AccessPolicy.CanControl(s, actor, c.Id)).Select(c => c.Id).ToArray());
    }
    public static bool CanLocate(CampaignState s, Guid actor, Guid character) => s.Arena?.Instance is null || Scene(s, actor).Tokens.Any(t => t.CharacterId == character);
    public static ArenaView? Project(CampaignState s, Guid actor)
    {
        if (!AccessPolicy.IsMember(s, actor)) return null;
        if (s.Arena is not { } arena) return null;
        var gm = AccessPolicy.IsGameMaster(s, actor); var revision = Revision(s, actor);
        if (arena.Instance is not { } map) return gm ? new(revision, null, null, "", null, null, [], [], [], null, arena.Definitions) : null;
        var e = CombatEngine.Find(s, map.EncounterId); if (e is null) return null;
        var scene = Scene(s, actor);
        var profiles = map.Profiles.Where(p => gm || AccessPolicy.CanControl(s, actor, p.CharacterId)).Select(p =>
        {
            var effective = RacialCapabilityRules.FlightProfile(s, e, p);
            if (gm) return effective;
            var known = (p.TeleportEnergyPolicyIds ?? []).All(id => (s.Characters.Single(c => c.Id == p.CharacterId).Sheet?.Resources?.Policies ?? []).Any(policy => policy.Id == id && policy.KnownToController));
            var racialKnown = p.RacialFlight is null || RacialArsenalProjection.Known(s, actor, e.Participants.Single(n => n.Profile.CharacterId == p.CharacterId).Profile).Contains(p.RacialFlight);
            return effective with
            {
                RacialFlight = racialKnown ? p.RacialFlight : null,
                Modes = racialKnown ? effective.Modes : p.Modes.Where(m => m != NavigationMode.Fly).ToArray(),
                RacialFlightMultiplier = racialKnown ? effective.RacialFlightMultiplier : null,
                Source = "",
                PositionKnownToCharacters = null,
                TeleportRange = known ? p.TeleportRange : null,
                TeleportCost = known ? p.TeleportCost : null,
                TeleportActionCost = known ? p.TeleportActionCost : null,
                TeleportEnergyPolicyIds = known ? p.TeleportEnergyPolicyIds : [],
                IntangibleObstacleIds = (p.IntangibleObstacleIds ?? []).Where(id => scene.Entities.Any(en => en.Id == id)).ToArray()
            };
        }).ToArray();
        var trajectory = map.Trajectory is { } tr && (gm || AccessPolicy.CanControl(s, actor, tr.ActorId))
            ? new ArenaTrajectoryView(tr.ActorId, [CombatValidation.Participant(e, tr.ActorId).Profile.Position, .. tr.Path.Skip(tr.Index)], tr.NeedsConfirmation, tr.StrahlAmplified) : null;
        return new(revision, map.Definition.Id, map.Definition.Version, map.Definition.Name, scene.Bounds, scene.Settings, scene.Entities,
            scene.Tokens.Select(t =>
            {
                var sheet = s.Characters.Single(c => c.Id == t.CharacterId).Sheet; var control = gm || AccessPolicy.CanControl(s, actor, t.CharacterId);
                return new ArenaTokenView(t.CharacterId, t.Position, t.Body, control ? sheet?.CurrentHp : null, control && sheet is not null ? SheetRules.HpMaximum(sheet) : null);
            }).ToArray(),
            profiles, trajectory, gm ? arena.Definitions : null, map.EncounterId);
    }
    public static CampaignState Refresh(CampaignState before, CampaignState after)
    {
        if (after.Arena is not { } arena) return after;
        var revisions = after.Members.Where(m => m.Role == CampaignRole.Player).Select(m =>
        {
            var old = Project(before, m.UserId); var next = Project(after, m.UserId);
            var changed = (before.Table?.Paused ?? false) != (after.Table?.Paused ?? false)
                || JsonSerializer.Serialize(before.Arena?.Instance is null ? null : Scene(before, m.UserId)) != JsonSerializer.Serialize(after.Arena?.Instance is null ? null : Scene(after, m.UserId))
                || JsonSerializer.Serialize(old is null ? null : old with { Revision = 0 }) != JsonSerializer.Serialize(next is null ? null : next with { Revision = 0 })
                || CombatProjection.ControlledStateFingerprint(before, m.UserId, arena.Instance?.EncounterId) != CombatProjection.ControlledStateFingerprint(after, m.UserId, arena.Instance?.EncounterId);
            var prior = (arena.Revisions ?? []).FirstOrDefault(r => r.ActorId == m.UserId)?.Revision ?? 0;
            return new ArenaRevision(m.UserId, checked(prior + (changed ? 1 : 0)));
        }).ToArray();
        return after with { Arena = arena with { Revisions = revisions } };
    }
}
