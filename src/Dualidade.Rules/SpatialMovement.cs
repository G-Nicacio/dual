using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record DraggedBody(Guid CharacterId, BodyDimensions Body, Position3 Offset, string[]? IntangibleObstacleIds = null);

public static class SpatialMovement
{
    public static Position3 Translate(Position3 point, Position3 offset) => new(point.X + offset.X, point.Y + offset.Y, point.Z + offset.Z);
    public static DraggedBody[] Dragged(CampaignState state, Encounter encounter, Guid actor, SpatialScene scene, Guid[]? knownProfiles = null)
    {
        var origin = scene.Tokens.Single(t => t.CharacterId == actor).Position;
        return encounter.Participants.Where(p => p.Profile.CharacterId != actor && (p.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor))
            .Where(p => scene.Tokens.Any(t => t.CharacterId == p.Profile.CharacterId)).OrderBy(p => p.Profile.CharacterId).Select(p =>
            {
                var token = scene.Tokens.Single(t => t.CharacterId == p.Profile.CharacterId);
                var profile = state.Arena!.Instance!.Profiles.Single(n => n.CharacterId == token.CharacterId);
                return new DraggedBody(token.CharacterId, token.Body, new(token.Position.X - origin.X, token.Position.Y - origin.Y, token.Position.Z - origin.Z),
                    (knownProfiles?.Contains(token.CharacterId) == true ? profile.IntangibleObstacleIds ?? [] : []).Where(id => scene.Entities.Any(e => e.Id == id)).ToArray());
            }).ToArray();
    }
    private static NavigationProfile Profile(DraggedBody body) => new(body.CharacterId, body.Body, [], "", body.IntangibleObstacleIds);
    private static SpatialScene ForMember(SpatialScene scene, Guid actor, DraggedBody[] dragged, Guid member) => scene with
    {
        Tokens = scene.Tokens.Where(t => t.CharacterId == member || t.CharacterId != actor && !dragged.Any(d => d.CharacterId == t.CharacterId)).ToArray()
    };
    public static SpatialScene ForActor(SpatialScene scene, NavigationProfile profile, DraggedBody[] dragged) => ForMember(scene, profile.CharacterId, dragged, profile.CharacterId);
    public static bool DraggedSegments(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to, DraggedBody[] dragged) => dragged.All(d =>
        SpatialService.Segment(ForMember(scene, profile.CharacterId, dragged, d.CharacterId), Profile(d), Translate(from, d.Offset), Translate(to, d.Offset)));
    public static bool Segment(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to, DraggedBody[] dragged) =>
        SpatialService.Segment(ForActor(scene, profile, dragged), profile, from, to) && DraggedSegments(scene, profile, from, to, dragged);
    public static bool Destination(SpatialScene scene, NavigationProfile profile, Position3 point, DraggedBody[] dragged)
    {
        // Todos terminam deslocados juntos; as posições antigas não são obstáculos imóveis.
        var moved = scene with
        {
            Tokens = scene.Tokens.Select(t => t.CharacterId == profile.CharacterId ? t with { Position = point }
            : dragged.FirstOrDefault(d => d.CharacterId == t.CharacterId) is { } body ? t with { Position = Translate(point, body.Offset) } : t).ToArray()
        };
        return SpatialService.Destination(moved, profile, point)
            && dragged.All(d => SpatialService.Destination(moved, Profile(d), Translate(point, d.Offset)));
    }
}
