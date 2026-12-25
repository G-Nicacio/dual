using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SpatialService
{
    public static Position3 Lerp(Position3 a, Position3 b, decimal t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
    public static SpatialBounds Box(Position3 p, BodyDimensions body) => new(new(p.X - body.Width / 2, p.Y - body.Depth / 2, p.Z), new(p.X + body.Width / 2, p.Y + body.Depth / 2, p.Z + body.Height));
    public static bool Overlap(SpatialBounds a, SpatialBounds b, decimal tolerance = 0) => a.Minimum.X < b.Maximum.X - tolerance && a.Maximum.X > b.Minimum.X + tolerance
        && a.Minimum.Y < b.Maximum.Y - tolerance && a.Maximum.Y > b.Minimum.Y + tolerance && a.Minimum.Z < b.Maximum.Z - tolerance && a.Maximum.Z > b.Minimum.Z + tolerance;
    public static bool Within(SpatialBounds outer, SpatialBounds inner, decimal tolerance) => inner.Minimum.X >= outer.Minimum.X - tolerance && inner.Maximum.X <= outer.Maximum.X + tolerance
        && inner.Minimum.Y >= outer.Minimum.Y - tolerance && inner.Maximum.Y <= outer.Maximum.Y + tolerance && inner.Minimum.Z >= outer.Minimum.Z - tolerance && inner.Maximum.Z <= outer.Maximum.Z + tolerance;
    public static (decimal Enter, decimal Exit)? Interval(Position3 a, Position3 b, SpatialBounds box)
    {
        decimal enter = 0, exit = 1;
        foreach (var (start, end, min, max) in new[] { (a.X, b.X, box.Minimum.X, box.Maximum.X), (a.Y, b.Y, box.Minimum.Y, box.Maximum.Y), (a.Z, b.Z, box.Minimum.Z, box.Maximum.Z) })
        {
            var delta = end - start;
            if (delta == 0) { if (start < min || start > max) return null; continue; }
            var t1 = (min - start) / delta; var t2 = (max - start) / delta;
            enter = Math.Max(enter, Math.Min(t1, t2)); exit = Math.Min(exit, Math.Max(t1, t2)); if (enter > exit) return null;
        }
        return (enter, exit);
    }
    public static SpatialBounds Expanded(SpatialEntity entity, BodyDimensions body, decimal tolerance = 0)
    {
        var box = Box(entity.Position, entity.Body);
        return new(new(box.Minimum.X - body.Width / 2 - tolerance, box.Minimum.Y - body.Depth / 2 - tolerance, box.Minimum.Z - body.Height - tolerance),
            new(box.Maximum.X + body.Width / 2 + tolerance, box.Maximum.Y + body.Depth / 2 + tolerance, box.Maximum.Z + tolerance));
    }
    public static bool Enabled(SpatialEntity e) => e.Active && e.Integrity is not <= 0;
    public static bool Destination(SpatialScene scene, NavigationProfile profile, Position3 point)
    {
        var own = Box(point, profile.Body); var eps = scene.Settings.Tolerance;
        return Within(scene.Bounds, own, eps)
            && !scene.Entities.Any(e => Enabled(e) && e.BlocksMovement && !(profile.IntangibleObstacleIds ?? []).Contains(e.Id) && Overlap(own, Box(e.Position, e.Body), eps))
            && !scene.Tokens.Any(t => t.CharacterId != profile.CharacterId && Overlap(own, Box(t.Position, t.Body), eps));
    }
    public static bool Segment(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to, bool destination = false)
    {
        var eps = scene.Settings.Tolerance;
        if (!Within(scene.Bounds, Box(from, profile.Body), eps) || !Within(scene.Bounds, Box(to, profile.Body), eps)) return false;
        foreach (var entity in scene.Entities.Where(e => Enabled(e) && e.BlocksMovement && !(profile.IntangibleObstacleIds ?? []).Contains(e.Id)))
            if (Interval(from, to, Expanded(entity, profile.Body, -eps)) is { } interval && interval.Exit - interval.Enter > eps) return false;
        var actor = scene.Tokens.Single(t => t.CharacterId == profile.CharacterId);
        foreach (var token in scene.Tokens.Where(t => t.CharacterId != actor.CharacterId && (actor.Team is null || actor.Team != t.Team)))
            if (Interval(from, to, Expanded(new("token", "token", token.Position, token.Body), profile.Body, -eps)) is { } interval && interval.Exit - interval.Enter > eps) return false;
        // Evita tocar quinas num segmento diagonal mesmo sem entrar no interior do volume.
        if (from.X != to.X && from.Y != to.Y && scene.Entities.Any(e => Enabled(e) && e.BlocksMovement && !(profile.IntangibleObstacleIds ?? []).Contains(e.Id)
            && Interval(from, to, Expanded(e, profile.Body)) is { } hit && hit.Enter > eps && hit.Exit < 1 - eps)) return false;
        return !destination || Destination(scene, profile, to);
    }
    public static decimal Distance(Position3 a, BodyDimensions da, Position3 b, BodyDimensions db)
    {
        var aa = Box(a, da); var bb = Box(b, db);
        var dx = Math.Max(0, Math.Max(aa.Minimum.X - bb.Maximum.X, bb.Minimum.X - aa.Maximum.X));
        var dy = Math.Max(0, Math.Max(aa.Minimum.Y - bb.Maximum.Y, bb.Minimum.Y - aa.Maximum.Y));
        var dz = Math.Max(0, Math.Max(aa.Minimum.Z - bb.Maximum.Z, bb.Minimum.Z - aa.Maximum.Z));
        return CombatMath.Distance(new(0), new(dx, dy, dz));
    }
    public static Position3 Centre(SpatialToken token) => token.Position with { Z = token.Position.Z + token.Body.Height / 2 };
    public static bool Ray(SpatialScene scene, SpatialToken actor, SpatialToken target, bool vision = false) => !scene.Entities.Any(e => Enabled(e)
        && (vision ? e.BlocksVision : e.BlocksEffect) && Interval(Centre(actor), Centre(target), Box(e.Position, e.Body)) is not null);
    public static int Cover(SpatialScene scene, SpatialToken actor, SpatialToken target) => scene.Entities.Where(e => Enabled(e) && e.CoverBonus > 0
        && Interval(Centre(actor), Centre(target), Box(e.Position, e.Body)) is not null).Select(e => e.CoverBonus).DefaultIfEmpty(0).Max();
    public static decimal Cost(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to, NavigationMode mode, decimal actorFactor)
    {
        var intervals = scene.Entities.Where(e => Enabled(e) && e.TerrainMultiplier > 1).Select(e => (Entity: e, Span: Interval(from, to, Box(e.Position, e.Body)))).Where(x => x.Span is not null).ToArray();
        var cuts = intervals.SelectMany(x => new[] { x.Span!.Value.Enter, x.Span.Value.Exit }).Append(0).Append(1).Distinct().Order().ToArray(); decimal fraction = 0;
        for (var i = 1; i < cuts.Length; i++)
        {
            var mid = (cuts[i] + cuts[i - 1]) / 2;
            var multiplier = intervals.Where(x => x.Span!.Value.Enter <= mid && x.Span.Value.Exit >= mid).Select(x => ReviewedMobility.TerrainMultiplier(x.Entity, profile, mode)).DefaultIfEmpty(1).Max();
            fraction += (cuts[i] - cuts[i - 1]) * multiplier;
        }
        return checked(CombatMath.Distance(from, to) * fraction * actorFactor * (mode is NavigationMode.Climb or NavigationMode.Swim ? 2 : 1)
            / (mode == NavigationMode.Fly ? profile.RacialFlightMultiplier ?? 1 : 1));
    }
    private static bool Supported(SpatialScene scene, NavigationProfile p, Position3 a, Position3 b)
    {
        if (Math.Abs(a.Z - scene.Bounds.Minimum.Z) <= scene.Settings.Tolerance) return true;
        var intervals = scene.Entities.Where(e => Enabled(e) && e.BlocksMovement && Math.Abs(e.Position.Z + e.Body.Height - a.Z) <= scene.Settings.Tolerance)
            .Select(e =>
            {
                var box = Box(e.Position, e.Body);
                return new SpatialBounds(new(box.Minimum.X + p.Body.Width / 2, box.Minimum.Y + p.Body.Depth / 2, a.Z - scene.Settings.Tolerance),
                    new(box.Maximum.X - p.Body.Width / 2, box.Maximum.Y - p.Body.Depth / 2, a.Z + scene.Settings.Tolerance));
            }).Where(box => box.Maximum.X >= box.Minimum.X && box.Maximum.Y >= box.Minimum.Y)
            .Select(box => Interval(a, b, box)).Where(i => i is not null).Select(i => i!.Value).OrderBy(i => i.Enter).ToArray();
        decimal covered = 0;
        foreach (var interval in intervals) { if (interval.Enter > covered + scene.Settings.Tolerance) return false; covered = Math.Max(covered, interval.Exit); }
        return covered >= 1 - scene.Settings.Tolerance;
    }
    public static bool ModeValid(SpatialScene scene, NavigationProfile p, Position3 a, Position3 b, NavigationMode mode) => p.Modes.Contains(mode)
        && (mode != NavigationMode.Walk || a.Z == b.Z && Supported(scene, p, a, b))
        && (mode is not (NavigationMode.Climb or NavigationMode.Swim) || scene.Entities.Any(e => Enabled(e) && e.TerrainMode == mode && Interval(a, b, Expanded(e, p.Body)) is { Enter: <= 0, Exit: >= 1 }));
}
