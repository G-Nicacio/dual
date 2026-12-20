using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SimultaneousContactsFollowInitiativeAndDestroyedStructureNeverChargesNextReactor(bool firstDestroys)
    {
        var state = Both(KlatkaDefinition(Ready(map: true)), x: 3.6m);
        var third = Guid.Parse("00000000-0000-4000-8000-000000000001"); var e = Encounter(state); var b = e.Participants.Single(p => p.Profile.CharacterId == B);
        var map = state.Arena!.Instance!;
        state = state with
        {
            Characters = [.. state.Characters, state.Characters.Single(c => c.Id == B) with { Id = third, Name = "Terceiro sintético" }],
            Encounters = [e with { Order = [A, B, third], Participants = [.. e.Participants, b with { Profile = b.Profile with { CharacterId = third, Position = new(3.6m, 1) } }] }],
            Arena = state.Arena with { Instance = map with { Profiles = [.. map.Profiles, map.Profiles.Single(p => p.CharacterId == B) with { CharacterId = third }] } }
        };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var pending = Encounter(state).Pending!; Assert.Equal(B, pending.ReactorId); Assert.Equal(third, Assert.Single(pending.ContactQueue!));
        var root = pending.Plan.RegionId;
        if (!firstDestroys)
        {
            state = Do(state, new(CombatAction.React, ActorId: B));
            state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
            Assert.Equal(third, Encounter(state).Pending!.ReactorId);
        }
        var actor = firstDestroys ? B : third;
        state = Do(state, Use(RacialCapabilityKind.Rozbicie, new(Pin(RacialCapabilityKind.Rozbicie), EntityId: root), actor) with { PhysicalRolls = [new(20, 20)] });
        Assert.Null(Encounter(state).Pending); Assert.Empty(Character(state, A).Resources!.Arsenal!.Active);
        var uncharged = firstDestroys ? third : B;
        Assert.Equal(9000, Character(state, uncharged).CurrentEnergy);
        Assert.Equal(0, Encounter(state).Participants.Single(p => p.Profile.CharacterId == uncharged).ReactionsUsed);
    }
}
