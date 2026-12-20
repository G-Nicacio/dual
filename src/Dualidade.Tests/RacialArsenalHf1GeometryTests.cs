using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void Hf1FlyingBodyIntersectingCeilingFitsInsideAfterFailure()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state); var map = state.Arena!.Instance!;
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(1, 0, 5) } } : p).ToArray() }], Arena = state.Arena with { Instance = map with { Profiles = map.Profiles.Select(p => p.CharacterId == B ? p with { Modes = [NavigationMode.Fly] } : p).ToArray() } } };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, 1)] }); state = Do(state, new(CombatAction.React, ActorId: B));
        Assert.Equal(new Position3(1, 0, 4), Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Profile.Position); Assert.Null(Encounter(state).Pending);
    }
    [Fact]
    public void Hf1InteriorObstacleWithoutRoomPausesFormationWithoutNewRollOrDamage()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state);
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p with { Profile = p.Profile with { Position = p.Profile.CharacterId == A ? new(-10) : new(3.49m) } }).ToArray() }] };
        var obstacle = new SpatialEntity("inside", "Bloco aprovado", new(-.25m), new(5.5m, 6, 6), Source: "Fixture", Public: true);
        var placed = ArenaRules.Admin(state, new(ArenaAction.UpsertEntity, Entity: obstacle, Reason: "Fixture")); Assert.True(placed.IsSuccess, placed.Error); state = placed.Value!;
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, 1)] }); var cursor = Encounter(state).RandomCursor;
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.NotNull(Encounter(state).Pending); Assert.Equal(cursor, Encounter(state).RandomCursor);
        var removed = ArenaRules.Admin(state, new(ArenaAction.RemoveEntity, EntityId: obstacle.Id, Reason: "Arbitragem geométrica")); Assert.True(removed.IsSuccess, removed.Error);
        state = Do(removed.Value!, new(CombatAction.React, ActorId: B)); Assert.Null(Encounter(state).Pending); Assert.Equal(cursor, Encounter(state).RandomCursor);
    }
}
