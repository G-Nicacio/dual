using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class NavigationService
{
    private readonly record struct Cell(int X, int Y, int Z);
    private sealed record SearchResult(Position3[] Path, decimal Cost, int Expanded, Position3[] Reachable);
    private static readonly ConcurrentDictionary<string, SearchResult> Cache = new();
    public static string Fingerprint<T>(T data) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data))));
    public static string SceneFingerprint(SpatialScene scene, NavigationProfile profile) => Fingerprint(new { Scene = scene, Profile = profile });
    public static decimal ActorFactor(Encounter e, Guid actor) => (CombatValidation.Participant(e, actor).Conditions ?? []).Any(c => c.DefinitionId == "prone")
        || e.Participants.Any(p => (p.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor)) ? 2 : 1;
    public static Result<SpatialPlan> Plan(SpatialScene scene, NavigationProfile profile, NavigationMode mode, Position3? destination,
        decimal available, decimal factor = 1, SpatialToken? target = null, CombatAttack? attack = null, bool allowPartial = false, DraggedBody[]? dragged = null)
    {
        try
        {
            dragged ??= [];
            if (!profile.Modes.Contains(mode) || available < 0 || factor < 1 || destination is null && target is null) return Result<SpatialPlan>.Fail("spatial_invalid_plan");
            var actor = scene.Tokens.Single(t => t.CharacterId == profile.CharacterId);
            if (target is null && (!SpatialMovement.Destination(scene, profile, destination!, dragged) || mode == NavigationMode.Walk && actor.Position.Z != destination!.Z)) return Result<SpatialPlan>.Fail("spatial_no_route");
            var searched = Search(scene, profile, mode, destination, available, factor, target, attack, false, dragged);
            if (!searched.IsSuccess) return Result<SpatialPlan>.Fail(searched.Error!);
            var result = searched.Value!; var path = result.Path; var cost = result.Cost; var complete = cost <= available;
            if (!complete && allowPartial)
            {
                var partial = new List<Position3> { path[0] }; decimal spent = 0, legalCost = 0;
                var legalCount = SpatialMovement.Destination(scene, profile, path[0], dragged) ? 1 : 0;
                for (var i = 1; i < path.Length; i++)
                {
                    var edge = SpatialService.Cost(scene, profile, path[i - 1], path[i], mode, factor);
                    if (spent + edge > available) break;
                    spent += edge; partial.Add(path[i]);
                    if (SpatialMovement.Destination(scene, profile, path[i], dragged)) { legalCount = partial.Count; legalCost = spent; }
                }
                if (legalCount == 0) return Result<SpatialPlan>.Fail("spatial_no_route");
                path = partial.Take(legalCount).ToArray(); cost = legalCost;
            }
            var risks = scene.Entities.Where(e => SpatialService.Enabled(e) && e.Trigger is not null && path.Zip(path.Skip(1)).Any(edge => SpatialService.Interval(edge.First, edge.Second, SpatialService.Expanded(e, profile.Body)) is not null))
                .Select(e => e.Name).Concat(scene.Tokens.Where(t => t.CharacterId != actor.CharacterId && !dragged.Any(d => d.CharacterId == t.CharacterId) && (actor.Team is null || actor.Team != t.Team)
                    && t.KnownThreatRange is { } reach && path.Any(p => SpatialService.Distance(p, actor.Body, t.Position, t.Body) <= reach + scene.Settings.Resolution)).Select(_ => "Possível reação de participante conhecido")).Distinct().ToArray();
            var fingerprint = Fingerprint(new { Scene = SceneFingerprint(scene, profile), Dragged = dragged, Mode = mode, Path = path, Cost = cost, Available = available, Target = target?.CharacterId, Attack = attack?.Id, Partial = allowPartial });
            return Result<SpatialPlan>.Success(new(profile.CharacterId, mode, path, cost, available, complete, !complete && allowPartial, target?.CharacterId, attack?.Id, risks, fingerprint, result.Expanded));
        }
        catch (OverflowException) { return Result<SpatialPlan>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<SpatialPlan>.Fail("spatial_invalid_plan"); }
    }
    public static Result<Position3[]> Reachable(SpatialScene scene, NavigationProfile p, NavigationMode mode, decimal available, decimal factor = 1, DraggedBody[]? dragged = null)
    {
        var result = Search(scene, p, mode, null, available, factor, null, null, true, dragged ?? []);
        return result.IsSuccess ? Result<Position3[]>.Success(result.Value!.Reachable) : Result<Position3[]>.Fail(result.Error!);
    }
    private static Result<SearchResult> Search(SpatialScene scene, NavigationProfile profile, NavigationMode mode, Position3? destination, decimal available,
        decimal factor, SpatialToken? target, CombatAttack? attack, bool region, DraggedBody[] dragged)
    {
        var key = Fingerprint(new { Scene = scene, Profile = profile, Dragged = dragged, Mode = mode, Destination = destination, Available = available, Factor = factor, Target = target, Attack = attack, Region = region });
        if (Cache.TryGetValue(key, out var cached)) return Result<SearchResult>.Success(cached);
        var step = scene.Settings.Resolution; var bounds = scene.Bounds; var source = scene.Tokens.Single(t => t.CharacterId == profile.CharacterId);
        var vertical = mode != NavigationMode.Walk; var width = checked((int)decimal.Ceiling((bounds.Maximum.X - bounds.Minimum.X) / step));
        var depth = checked((int)decimal.Ceiling((bounds.Maximum.Y - bounds.Minimum.Y) / step)); var height = vertical ? checked((int)decimal.Ceiling((bounds.Maximum.Z - bounds.Minimum.Z) / step)) : 0;
        var start = new Cell(-1, -1, -1); var end = new Cell(-2, -2, -2);
        Position3 Point(Cell c) => c == start ? source.Position : c == end ? destination! : new(bounds.Minimum.X + c.X * step, bounds.Minimum.Y + c.Y * step, vertical ? bounds.Minimum.Z + c.Z * step : source.Position.Z);
        var carriedTarget = dragged.FirstOrDefault(d => d.CharacterId == target?.CharacterId);
        SpatialToken TargetAt(Position3 p) => carriedTarget is null ? target! : target! with { Position = SpatialMovement.Translate(p, carriedTarget.Offset) };
        decimal Heuristic(Position3 p) => region || carriedTarget is not null ? 0 : target is null ? CombatMath.Distance(p, destination!)
            : Math.Max(0, SpatialService.Distance(p, profile.Body, target.Position, target.Body) - attack!.ReachMetres);
        bool Goal(Position3 p) => !region && SpatialMovement.Destination(scene, profile, p, dragged) && (target is null ? p == destination
            : SpatialService.Distance(p, profile.Body, TargetAt(p).Position, target.Body) <= attack!.ReachMetres
                && SpatialService.Ray(scene, source with { Position = p }, TargetAt(p)));
        var queue = new PriorityQueue<Cell, (decimal, long)>(); var distances = new Dictionary<Cell, decimal> { [start] = 0 }; var parents = new Dictionary<Cell, Cell>();
        var closed = new HashSet<Cell>(); long sequence = 0; queue.Enqueue(start, (Heuristic(source.Position), sequence++)); Cell? goal = null; var expanded = 0;
        while (queue.TryDequeue(out var current, out _))
        {
            if (!closed.Add(current)) continue;
            if (++expanded > scene.Settings.MaximumNodes) return Result<SearchResult>.Fail("spatial_search_limit");
            var at = Point(current); var spent = distances[current]; if (Goal(at)) { goal = current; break; }
            var neighbours = new List<Cell>();
            if (current == start)
            {
                var ix = (int)decimal.Floor((at.X - bounds.Minimum.X) / step); var iy = (int)decimal.Floor((at.Y - bounds.Minimum.Y) / step); var iz = vertical ? (int)decimal.Floor((at.Z - bounds.Minimum.Z) / step) : 0;
                for (var x = ix - 1; x <= ix + 1; x++) for (var y = iy - 1; y <= iy + 1; y++) for (var z = vertical ? iz - 1 : 0; z <= (vertical ? iz + 1 : 0); z++) neighbours.Add(new(x, y, z));
            }
            else
                for (var x = -1; x <= 1; x++)
                    for (var y = -1; y <= 1; y++)
                        for (var z = vertical ? -1 : 0; z <= (vertical ? 1 : 0); z++)
                            if (x != 0 || y != 0 || z != 0) neighbours.Add(new(current.X + x, current.Y + y, current.Z + z));
            if (!region && destination is not null && CombatMath.Distance(at, destination) <= step * 2) neighbours.Add(end);
            foreach (var next in neighbours.Distinct())
            {
                if (next != end && (next.X < 0 || next.X > width || next.Y < 0 || next.Y > depth || next.Z < 0 || next.Z > height)) continue;
                var point = Point(next); if (point == at || closed.Contains(next)) continue;
                if (!SpatialService.ModeValid(scene, profile, at, point, mode) || !SpatialMovement.Segment(scene, profile, at, point, dragged)) continue;
                var value = checked(spent + SpatialService.Cost(scene, profile, at, point, mode, factor));
                if (region && value > available || distances.TryGetValue(next, out var old) && old <= value) continue;
                distances[next] = value; parents[next] = current; queue.Enqueue(next, (value + Heuristic(point), sequence++));
            }
        }
        if (!region && goal is null) return Result<SearchResult>.Fail("spatial_no_route");
        var path = new List<Position3>(); var cursor = goal ?? start;
        while (true) { path.Add(Point(cursor)); if (cursor == start) break; cursor = parents[cursor]; }
        path.Reverse();
        var reachable = region ? distances.Where(pair => closed.Contains(pair.Key) && SpatialMovement.Destination(scene, profile, Point(pair.Key), dragged)).Select(pair => Point(pair.Key)).ToArray() : [];
        var found = new SearchResult(path.ToArray(), goal is { } g ? distances[g] : 0, expanded, reachable);
        if (Cache.Count >= 64) Cache.Clear(); if (found.Reachable.Length <= 20000) Cache.TryAdd(key, found);
        return Result<SearchResult>.Success(found);
    }
}
