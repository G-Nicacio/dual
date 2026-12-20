using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void Hf1MultiplePartiallyIntersectedBodiesResolveInInitiativeWithoutTouchingAnOutsideBody()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state); var b = e.Participants.Single(p => p.Profile.CharacterId == B); var map = state.Arena!.Instance!; var profile = map.Profiles.Single(p => p.CharacterId == B);
        state = state with
        {
            Characters = [.. state.Characters, state.Characters.Single(c => c.Id == B) with { Id = PriorityFirst }, state.Characters.Single(c => c.Id == B) with { Id = PriorityLast }],
            Encounters = [e with { Order = [A, PriorityFirst, B, PriorityLast], Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(2.8m) } } : p), b with { Profile = b.Profile with { CharacterId = PriorityFirst, Position = new(-2.8m) } }, b with { Profile = b.Profile with { CharacterId = PriorityLast, Position = new(10) } }] }],
            Arena = state.Arena with { Instance = map with { Profiles = [.. map.Profiles, profile with { CharacterId = PriorityFirst }, profile with { CharacterId = PriorityLast }] } }
        };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, 1), new(20, 1)] });
        var formation = Encounter(state).Pending!.Formation!; Assert.Equal(new[] { PriorityFirst, B }, formation.Victims.Select(v => v.CharacterId)); var cursor = Encounter(state).RandomCursor;
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst)); state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.Null(Encounter(state).Pending); Assert.Equal(cursor, Encounter(state).RandomCursor);
        Assert.Equal(new Position3(10), CombatValidation.Participant(Encounter(state), PriorityLast).Profile.Position);
        Assert.All(new[] { PriorityFirst, B }, id => Assert.True(SpatialService.Within(SpatialService.Box(new(0), new(6, 6, 6)), SpatialService.Box(CombatValidation.Participant(Encounter(state), id).Profile.Position, new(1, 1, 2)), .00001m)));
    }
    [Fact]
    public void Hf1OccupiedExternalDestinationIsRefusedAndAnUnoccupiedContinuousEscapeIsOffered()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state); var b = e.Participants.Single(p => p.Profile.CharacterId == B); var map = state.Arena!.Instance!;
        state = state with
        {
            Characters = [.. state.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { Skills = [new("reflexes", 50)] } } : c), state.Characters.Single(c => c.Id == B) with { Id = PriorityFirst }],
            Encounters = [e with { Order = [A, B, PriorityFirst], Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(2.8m) } } : p), b with { Profile = b.Profile with { CharacterId = PriorityFirst, Position = new(4.5m) } }] }],
            Arena = state.Arena with { Instance = map with { Profiles = [.. map.Profiles, map.Profiles.Single(p => p.CharacterId == B) with { CharacterId = PriorityFirst }] } }
        };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, 20)] });
        var stable = JsonSerializer.Serialize(state); Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.React, ActorId: B, Destination: new(3.600001m))).IsSuccess); Assert.Equal(stable, JsonSerializer.Serialize(state));
        var f = Encounter(state).Pending!.Formation!; var destination = RacialFormationRules.Suggest(state, Encounter(state), f, f.Victims[0]); Assert.NotNull(destination); Assert.NotEqual(new Position3(3.600001m), destination);
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.Null(Encounter(state).Pending); Assert.Equal(destination, CombatValidation.Participant(Encounter(state), B).Profile.Position);
    }
    [Fact]
    public void Hf1EarlierConventionalAllyShieldIsCommittedOnlyOnceAndLaterShieldsAreUnavailable()
    {
        var state = PriorityFixture(); state = Do(state, Use(RacialCapabilityKind.Bastion, actor: PriorityFirst));
        Assert.Equal(B, Encounter(state).Pending!.ReactorId); Assert.NotNull(Encounter(state).Pending!.Bastion);
        var energy = Character(state, PriorityFirst).CurrentEnergy; Assert.Equal(1, CombatValidation.Participant(Encounter(state), PriorityFirst).ReactionsUsed);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Bastion, actor: B)).IsSuccess);
        state = Do(state, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 10)])); Assert.Null(Encounter(state).Pending);
        Assert.Equal(energy, Character(state, PriorityFirst).CurrentEnergy); Assert.Equal(400, Character(state, B).CurrentHp);
        Assert.Equal(0, CombatValidation.Participant(Encounter(state), PriorityLast).ReactionsUsed);
    }
}
