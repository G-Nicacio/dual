using Dualidade.Domain;

namespace Dualidade.Rules;

public static class PerceptionService
{
    public static SpatialEntity[] Entities(MapInstance map) => map.Definition.Entities.Where(e => !map.DynamicEntities.Any(d => d.Id == e.Id)).Concat(map.DynamicEntities).OrderBy(e => e.Id, StringComparer.Ordinal).ToArray();
    public static SpatialScene Scene(CampaignState state, Encounter encounter, bool master = true, Guid[]? visible = null, Guid[]? controlled = null)
    {
        var map = state.Arena!.Instance!; visible ??= []; controlled ??= [];
        var entities = Entities(map).Where(e => master || e.Public || (e.KnownToCharacters ?? []).Intersect(controlled).Any()).Select(e => master ? e : e with
        {
            Source = "",
            Rupture = null,
            Properties = (e.Properties ?? []).Where(property => property == "mundane" || ObjectRules.IsMaterial(property)).ToArray(),
            KnownToCharacters = null,
            Triggered = e.Trigger?.Known == true && e.Triggered,
            Trigger = e.Trigger is { Known: true } trigger ? trigger with { Source = "" } : null
        }).ToArray();
        var allTokens = encounter.Participants.Select(p =>
        {
            var profile = map.Profiles.Single(n => n.CharacterId == p.Profile.CharacterId);
            return new SpatialToken(p.Profile.CharacterId, p.Profile.Position, profile.Body, p.Profile.Team, master ? p.Profile.Attacks.Select(a => a.ReachMetres).DefaultIfEmpty(0).Max() : profile.PublicThreatRange);
        }).ToArray();
        var fullScene = new SpatialScene(map.Definition.Bounds, map.Definition.Settings, Entities(map), allTokens);
        var tokens = allTokens.Where(t => master || controlled.Contains(t.CharacterId) || visible.Contains(t.CharacterId) && !EnergySense.Concealed(encounter, fullScene, t, controlled) && (
            map.Profiles.Single(p => p.CharacterId == t.CharacterId) is { } target && (target.PublicPosition || (target.PositionKnownToCharacters ?? []).Intersect(controlled).Any())
            || allTokens.Where(o => controlled.Contains(o.CharacterId) && !(encounter.Participants.Single(p => p.Profile.CharacterId == o.CharacterId).Conditions ?? []).Any(c => c.DefinitionId is "blind" or "unconscious")).Any(o => map.Profiles.Single(p => p.CharacterId == o.CharacterId).VisionRange is { } range
                && SpatialService.Distance(o.Position, o.Body, t.Position, t.Body) <= range && SpatialService.Ray(fullScene, o, t, true)))).ToArray();
        if (!master) tokens = tokens.Select(t => t with { Team = t.Team is null ? null : "team:" + Array.FindIndex(tokens, other => other.Team == t.Team) }).ToArray();
        return new(map.Definition.Bounds, map.Definition.Settings, entities, tokens);
    }
}
