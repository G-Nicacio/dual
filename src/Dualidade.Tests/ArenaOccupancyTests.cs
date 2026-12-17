using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ArenaExecutionTests;

namespace Dualidade.Tests;

public sealed class ArenaOccupancyTests
{
    [Fact]
    public void UnknownDraggedCapabilitiesDoNotChangeControllerPlanWhileMasterCanUseApprovedPassage()
    {
        var wall = new SpatialEntity("passage", "Parede", new(3, 6), new(1, 1, 3), Public: true, Source: "fixture");
        var s = Dragging([wall], true); var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(5, 5)); var baseline = Plan(s, change, B);
        s = s with { Arena = s.Arena! with { Instance = s.Arena!.Instance! with { Profiles = s.Arena.Instance.Profiles.Select(p => p.CharacterId == B ? p with { IntangibleObstacleIds = ["passage"] } : p).ToArray() } } };
        var observer = Plan(s, change, B); Assert.Equal(baseline.Fingerprint, observer.Fingerprint); Assert.Equal(baseline.Path, observer.Path);
        var master = Plan(s, change, A); Assert.Equal(8, master.Cost); Assert.All(master.Path, p => Assert.Equal(5, p.Y));
        s = Execute(s, change, A); Assert.Equal(new Position3(5, 5), Position(s, A)); Assert.Equal(new Position3(5, 6), Position(s, B)); Assert.Equal(master.Cost, Encounter(s).Turn!.MovementSpent);
    }
    private static readonly Guid C = Guid.Parse("00000000-0000-4000-8000-000000000014");
    private static Position3 Position(CampaignState s, Guid id) => CombatValidation.Participant(Encounter(s), id).Profile.Position;
    private static CampaignState Dragging(SpatialEntity[]? entities = null, bool wide = false)
    {
        var s = SetupArena(entities, Profile(B) with { Position = new(1, 6), Team = "dragged-team" });
        s = Do(s, new(CombatAction.AddCondition, TargetId: B, Condition: new("hold", "grappled", "fixture", A, Remaining: 10)));
        if (wide) s = s with { Arena = s.Arena! with { Instance = s.Arena!.Instance! with { Profiles = s.Arena.Instance.Profiles.Select(p => p.CharacterId == B ? p with { Body = new(1.5m, 1.5m, 1) } : p).ToArray() } } };
        return s;
    }
    private static CampaignState AddAlly(CampaignState s, bool visible)
    {
        var e = Encounter(s); var ally = e.Participants.Single(p => p.Profile.CharacterId == B) with { Profile = Profile(C) with { Position = new(4, 6), Team = "dragged-team" }, Conditions = [] };
        return s with
        {
            Characters = [.. s.Characters, s.Characters[0] with { Id = C, Name = "Aliado sintético", Sheet = Sheet() }],
            Encounters = [e with { Participants = [.. e.Participants, ally], Order = [.. e.Order, C] }],
            Arena = s.Arena! with { Instance = s.Arena!.Instance! with { Profiles = [.. s.Arena.Instance.Profiles, new(C, SpatialTests.Body, [NavigationMode.Walk], "fixture", PublicPosition: visible)] } }
        };
    }
    [Theory]
    [InlineData(3, 2, 2.5, 1.5)]
    [InlineData(1.5, .5, 1, 0)]
    public void PartialPreviewStopsAtLastLegalWaypointAndConfirmationSpendsExactlyThatCost(double allyX, double budget, double expectedX, double expectedCost)
    {
        var s = SetupArena(b: Profile(B) with { Position = new((decimal)allyX, 5), Team = "allies" }); var e = Encounter(s);
        s = s with { Encounters = [e with { Participants = e.Participants.Select(p => p with { Profile = p.Profile with { Team = "allies" } }).ToArray(), Turn = e.Turn! with { MovementSpent = 9 - (decimal)budget } }] };
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(7, 5), AllowPartial: true); var frozen = JsonSerializer.Serialize(s);
        var plan = Plan(s, change); Assert.True(plan.Partial); Assert.Equal(new Position3((decimal)expectedX, 5), plan.Path[^1]); Assert.Equal((decimal)expectedCost, plan.Cost);
        Assert.Equal(frozen, JsonSerializer.Serialize(s)); var spent = Encounter(s).Turn!.MovementSpent;
        s = Execute(s, change); Assert.Equal(plan.Path[^1], Position(s, A)); Assert.Equal(spent + plan.Cost, Encounter(s).Turn!.MovementSpent);
        Assert.Equal(new Position3((decimal)allyX, 5), Position(s, B)); Assert.True(Encounter(s).Turn!.MainAvailable);
        Assert.DoesNotContain(Encounter(s).Events!, ev => ev.Kind == "spatial_interrupted");
    }
    [Fact]
    public void DraggedWiderBodyUsesTheDetourAndBothBodiesReachConfirmedPositions()
    {
        var walls = new[] { new SpatialEntity("lower", "Parede", new(5, 2.25m), new(1, 4.5m, 3), Public: true, Source: "fixture"),
            new SpatialEntity("upper", "Parede", new(5, 7.5m), new(1, 4, 3), Public: true, Source: "fixture") };
        var s = Dragging(walls, true); var e = Encounter(s); s = s with { Encounters = [e with { Turn = e.Turn! with { MovementGrants = 4 } }] };
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(9, 5)); var frozen = JsonSerializer.Serialize(s); var plan = Plan(s, change);
        Assert.True(plan.CanComplete); Assert.Contains(plan.Path, p => p.Y >= 9.75m); Assert.Equal(frozen, JsonSerializer.Serialize(s));
        s = Execute(s, change); Assert.Equal(plan.Path[^1], Position(s, A)); Assert.Equal(new Position3(9, 6), Position(s, B));
        Assert.Equal(plan.Cost, Encounter(s).Turn!.MovementSpent); Assert.Null(Encounter(s).Pending); Assert.Null(s.Arena!.Instance!.Trajectory);
        Assert.DoesNotContain(Encounter(s).Events!, ev => ev.Kind == "spatial_interrupted");
    }
    [Fact]
    public void CorridorThatCannotFitDraggedBodyIsRejectedWithoutMovement()
    {
        var walls = new[] { new SpatialEntity("lower", "Parede", new(5, 2.25m), new(1, 4.5m, 3), Public: true, Source: "fixture"),
            new SpatialEntity("upper", "Parede", new(5, 8.75m), new(1, 6.5m, 3), Public: true, Source: "fixture") };
        var s = Dragging(walls, true); var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("spatial_no_route", ArenaRules.Plan(s, new(ArenaAction.Move, ActorId: A, Destination: new(9, 5)), ArenaProjection.Scene(s, A)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
    [Fact]
    public void DraggedBodyCannotFinishOnItsAllyButNearbyLegalDestinationConfirmsExactly()
    {
        var s = AddAlly(Dragging(), true); var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("spatial_no_route", ArenaRules.Plan(s, new(ArenaAction.Move, ActorId: A, Destination: new(4, 5)), ArenaProjection.Scene(s, A)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(3.5m, 5)); var plan = Plan(s, change); Assert.Equal(5, plan.Cost);
        s = Execute(s, change); Assert.Equal(plan.Path[^1], Position(s, A)); Assert.Equal(new Position3(3.5m, 6), Position(s, B));
        Assert.Equal(plan.Cost, Encounter(s).Turn!.MovementSpent); Assert.Equal(new Position3(4, 6), Position(s, C));
        Assert.DoesNotContain(Encounter(s).Events!, ev => ev.Kind == "spatial_interrupted");
    }
    [Theory]
    [InlineData(.5, 4, 3, 4)]
    [InlineData(2, 4.5, 2.5, 3)]
    public void HiddenAllyStillPreventsDraggedBodyOverlapAndOnlyExecutedPrefixIsCharged(double allyWidth, double goalX, double expectedX, double expectedCost)
    {
        var s = AddAlly(Dragging(), false);
        s = s with { Arena = s.Arena! with { Instance = s.Arena!.Instance! with { Profiles = s.Arena.Instance.Profiles.Select(p => p.CharacterId == C ? p with { Body = p.Body with { Width = (decimal)allyWidth } } : p).ToArray() } } };
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new((decimal)goalX, 5));
        Assert.DoesNotContain(ArenaProjection.Scene(s, B).Tokens, t => t.CharacterId == C);
        var plan = Plan(s, change, B); Assert.Equal(new Position3((decimal)goalX, 5), plan.Path[^1]); Assert.Equal(((decimal)goalX - 1) * 2, plan.Cost);
        s = Execute(s, change, B); Assert.Equal(new Position3((decimal)expectedX, 5), Position(s, A)); Assert.Equal(new Position3((decimal)expectedX, 6), Position(s, B));
        Assert.Equal((decimal)expectedCost, Encounter(s).Turn!.MovementSpent); Assert.Null(s.Arena!.Instance!.Trajectory);
        Assert.False(SpatialService.Overlap(SpatialService.Box(Position(s, B), SpatialTests.Body), SpatialService.Box(Position(s, C), SpatialTests.Body with { Width = (decimal)allyWidth })));
        Assert.DoesNotContain(C.ToString(), JsonSerializer.Serialize(ArenaProjection.Project(s, B)));
    }
    [Fact]
    public void PartialDraggingAndReachableRegionRequireLegalStopsForBothBodies()
    {
        var s = AddAlly(Dragging(), true); var e = Encounter(s); s = s with { Encounters = [e with { Turn = e.Turn! with { MovementSpent = 3 } }] };
        var scene = ArenaProjection.Scene(s, A); var profile = s.Arena!.Instance!.Profiles.Single(p => p.CharacterId == A);
        var dragged = SpatialMovement.Dragged(s, Encounter(s), A, scene);
        var reachable = NavigationService.Reachable(scene, profile, NavigationMode.Walk, 6, 2, dragged); Assert.True(reachable.IsSuccess, reachable.Error);
        Assert.Contains(new Position3(3.5m, 5), reachable.Value!); Assert.DoesNotContain(new Position3(4, 5), reachable.Value!);
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(7, 5), AllowPartial: true); var plan = Plan(s, change);
        Assert.True(plan.Partial); Assert.Equal(new Position3(3.5m, 5), plan.Path[^1]); Assert.Equal(5, plan.Cost);
        s = Execute(s, change); Assert.Equal(plan.Path[^1], Position(s, A)); Assert.Equal(new Position3(3.5m, 6), Position(s, B)); Assert.Equal(8, Encounter(s).Turn!.MovementSpent);
    }
    [Fact]
    public void DraggedParticipantMovesWithPullerAndCannotTriggerAnOpportunityAgainstIt()
    {
        var s = SetupArena(b: Profile(B) with { Position = new(1, 7.5m) });
        s = Do(s, new(CombatAction.AddCondition, TargetId: B, Condition: new("hold", "grappled", "fixture", A, Remaining: 10)));
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(3, 5)); var plan = Plan(s, change);
        Assert.Empty(plan.KnownRisks);
        s = Execute(s, change); Assert.Equal(plan.Path[^1], Position(s, A)); Assert.Equal(new Position3(3, 7.5m), Position(s, B));
        Assert.Equal(plan.Cost, Encounter(s).Turn!.MovementSpent); Assert.Null(Encounter(s).Pending);
    }
    [Fact]
    public void PullingTheAttackTargetTogetherCannotReduceItsRelativeDistance()
    {
        var s = SetupArena(b: Profile(B) with { Position = new(1, 7.5m) });
        s = Do(s, new(CombatAction.AddCondition, TargetId: B, Condition: new("hold", "grappled", "fixture", A, Remaining: 10)));
        var e = Encounter(s); s = s with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [Attack() with { ReachMetres = 1 }] } } : p).ToArray() }] };
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("spatial_no_route", ArenaRules.Plan(s, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"), ArenaProjection.Scene(s, A)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s)); Assert.Equal(0, Encounter(s).Turn!.MovementSpent); Assert.True(Encounter(s).Turn!.MainAvailable);
        e = Encounter(s); s = s with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [Attack() with { ReachMetres = 2 }] } } : p).ToArray() }] };
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"); var plan = Plan(s, change); Assert.Single(plan.Path); Assert.Equal(0, plan.Cost);
        s = Execute(s, change); Assert.Equal("attack", Encounter(s).Pending!.Kind);
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 12)]));
        Assert.Equal(30, Character(s, B).CurrentHp); Assert.False(Encounter(s).Turn!.MainAvailable); Assert.Equal(0, Encounter(s).Turn!.MovementSpent);
    }
}
