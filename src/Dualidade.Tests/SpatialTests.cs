using System.Diagnostics;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class SpatialTests
{
    [Fact]
    public void WalkingAboveGroundNeedsAContinuousSupportingSurface()
    {
        var scene = Scene(start: new(1, 5, 3)); var profile = Profile([NavigationMode.Walk, NavigationMode.Fly]);
        Assert.False(NavigationService.Plan(scene, profile, NavigationMode.Walk, new(7, 5, 3), 30).IsSuccess);
        Assert.True(NavigationService.Plan(scene, profile, NavigationMode.Fly, new(7, 5, 3), 30).IsSuccess);
        var platform = new SpatialEntity("platform", "Plataforma", new(6, 5), new(12, 2, 3), Source: "fixture");
        Assert.True(NavigationService.Plan(scene with { Entities = [platform] }, profile, NavigationMode.Walk, new(7, 5, 3), 30).IsSuccess);
    }
    [Theory]
    [InlineData(NavigationMode.Climb)]
    [InlineData(NavigationMode.Swim)]
    public void ClimbingAndSwimmingNeedApprovedVolumesAndUseDoubleDistance(NavigationMode mode)
    {
        var profile = Profile([mode]); var scene = Scene();
        Assert.False(NavigationService.Plan(scene, profile, mode, new(3, 5, 2), 30).IsSuccess);
        var volume = new SpatialEntity("mode", "Volume pertinente", new(6, 6), new(12, 12, 8), false, false, false, TerrainMode: mode, Source: "fixture");
        var plan = Success(NavigationService.Plan(scene with { Entities = [volume] }, profile, mode, new(3, 5, 2), 30));
        Assert.InRange(plan.Cost, 5.6568m, 5.6569m);
    }
    public static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    public static readonly BodyDimensions Body = new(.5m, .5m, 1);
    public static NavigationProfile Profile(NavigationMode[]? modes = null) => new(A, Body, modes ?? [NavigationMode.Walk], "fixture");
    public static SpatialEntity Wall(decimal height = 3) => new("wall", "Muralha sintética", new(5, 5), new(1, 6, height), Source: "fixture", Public: true);
    public static SpatialScene Scene(SpatialEntity[]? entities = null, decimal resolution = 1, Position3? start = null, Position3? target = null)
        => new(new(new(0), new(12, 12, 8)), new(resolution), entities ?? [], [new(A, start ?? new(1, 5), Body, "A"), new(B, target ?? new(9, 5), Body, "B")]);
    private static SpatialPlan Success(Result<SpatialPlan> result) { Assert.True(result.IsSuccess, result.Error); return result.Value!; }
    [Fact]
    public void N001_N002_AttackPlansToReachSetAndGoesAroundWallInsteadOfTargetCell()
    {
        var scene = Scene([Wall()]); var attack = CombatEngineTests.Attack() with { ReachMetres = 1 };
        var near = Scene(start: new(8, 5));
        Assert.Single(Success(NavigationService.Plan(near, Profile(), NavigationMode.Walk, null, 30, target: near.Tokens[1], attack: attack)).Path);
        var dagger = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, null, 30, target: scene.Tokens[1], attack: attack));
        var spear = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, null, 30, target: scene.Tokens[1], attack: attack with { ReachMetres = 3 }));
        Assert.True(dagger.Cost > 7); Assert.True(spear.Cost < dagger.Cost); Assert.NotEqual(scene.Tokens[1].Position, dagger.Path[^1]);
        Assert.True(SpatialService.Distance(dagger.Path[^1], Body, scene.Tokens[1].Position, Body) <= 1);
        Assert.All(dagger.Path.Zip(dagger.Path.Skip(1)), edge => Assert.True(SpatialService.Segment(scene, Profile(), edge.First, edge.Second)));
        Assert.True(SpatialService.Ray(scene, scene.Tokens[0] with { Position = dagger.Path[^1] }, scene.Tokens[1]));
    }
    [Fact]
    public void N003_DiagonalCannotCutCornerAndAlliesCannotBeFinalDestination()
    {
        var scene = Scene([new("box", "Quina", new(2, 2), new(1, 1, 3))]);
        Assert.False(SpatialService.Segment(scene, Profile(), new(1, 2), new(2, 1)));
        var ally = scene with { Tokens = scene.Tokens.Select(t => t with { Team = "same" }).ToArray() };
        Assert.True(SpatialService.Segment(ally, Profile(), new(8, 5), new(10, 5)));
        Assert.False(SpatialService.Destination(ally, Profile(), new(9, 5)));
    }
    [Fact]
    public void N004_WeightedDistanceIsExactAndCheaperDetourWins()
    {
        var terrain = new SpatialEntity("rough", "Difícil", new(7.5m, 5), new(7, 4, 3), false, false, false, 2, Public: true);
        var scene = Scene([terrain], start: new(1, 5), target: new(11, 11));
        Assert.Equal(10, SpatialService.Cost(scene, Profile(), new(0, 5), new(7, 5), NavigationMode.Walk, 1));
        var path = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, new(11, 5), 50));
        Assert.True(path.Cost < 18); Assert.Contains(path.Path, p => p.Y < 3 || p.Y > 7);
    }
    [Fact]
    public void N005_FlightUsesHeightAndCannotCrossCeilingOrUnapprovedMode()
    {
        var scene = Scene([Wall(2)]); var flying = Profile([NavigationMode.Walk, NavigationMode.Fly]);
        var path = Success(NavigationService.Plan(scene, flying, NavigationMode.Fly, new(9, 5, 3), 40));
        Assert.Contains(path.Path, p => p.Z >= 2); Assert.Equal(3, path.Path[^1].Z);
        Assert.False(NavigationService.Plan(scene, Profile(), NavigationMode.Fly, new(9, 5, 3), 40).IsSuccess);
        Assert.False(SpatialService.Segment(scene with { Bounds = new(new(0), new(12, 12, 3)) }, flying, new(1, 5, 3), new(9, 5, 3)));
    }
    [Fact]
    public void N006_InsufficientMovementNeedsExplicitPartialAndNoStateMutation()
    {
        var scene = Scene(); var frozen = JsonSerializer.Serialize(scene);
        var full = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, new(7, 5), 2));
        Assert.False(full.CanComplete); Assert.False(full.Partial); Assert.Equal(6, full.Cost);
        var partial = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, new(7, 5), 2, allowPartial: true));
        Assert.True(partial.Partial); Assert.True(partial.Cost <= 2); Assert.NotEqual(new Position3(7, 5), partial.Path[^1]);
        Assert.Equal(frozen, JsonSerializer.Serialize(scene));
    }
    [Fact]
    public void N011_CacheUsesGeometryAndProfileAndDijkstraRespectsBudget()
    {
        var scene = Scene(); var first = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, new(7, 5), 40));
        var walled = scene with { Entities = [Wall()] };
        var second = Success(NavigationService.Plan(walled, Profile(), NavigationMode.Walk, new(7, 5), 40));
        Assert.NotEqual(first.Fingerprint, second.Fingerprint); Assert.True(second.Cost > first.Cost);
        var region = NavigationService.Reachable(walled, Profile(), NavigationMode.Walk, 3); Assert.True(region.IsSuccess, region.Error);
        Assert.All(region.Value!, p => Assert.True(CombatMath.Distance(scene.Tokens[0].Position, p) <= 3));
        Assert.DoesNotContain(new Position3(7, 5), region.Value!);
    }
    [Fact]
    public void ResolutionBenchmarkRecordsCostAndExpansionForHalfAndOneMetre()
    {
        foreach (var resolution in new[] { .5m, 1m })
        {
            var scene = Scene([Wall()], resolution); var timer = Stopwatch.StartNew();
            var plan = Success(NavigationService.Plan(scene, Profile(), NavigationMode.Walk, new(10, 5), 40)); timer.Stop();
            Console.WriteLine($"Navigation benchmark: resolution={resolution} cost={plan.Cost} nodes={plan.ExpandedNodes} ms={timer.Elapsed.TotalMilliseconds:F2}");
            Assert.InRange(plan.ExpandedNodes, 1, scene.Settings.MaximumNodes); Assert.True(plan.CanComplete);
        }
    }
}
