using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    private static CampaignState Hf2Maneuver()
    {
        var state = PriorityFixture(); var e = Encounter(state); var arena = Ready(map: true).Arena!;
        state = state with { Arena = arena with { Instance = arena.Instance! with { EncounterId = e.Id, Profiles = e.Participants.Select(n => new NavigationProfile(n.Profile.CharacterId, new(1, 1, 2), [NavigationMode.Walk], "Fixture")).ToArray() } }, Encounters = [e with { Pending = null, Participants = e.Participants.Select(n => n.Profile.CharacterId == A ? n with { Profile = n.Profile with { ManeuverApprovals = [new(ManeuverKind.Push, B, "Fixture")] } } : n).ToArray() }] };
        return Do(state, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Push, Destination: new(3)));
    }
    [Fact]
    public void Hf2FirstAnchorWins()
    {
        var state = Hf2Maneuver(); state = Do(state, Use(RacialCapabilityKind.Kotwica, actor: PriorityFirst));
        var first = Encounter(state).Pending!.PrimaryRacial; Assert.Equal(PriorityFirst, first!.ActorId);
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!; var stable = JsonSerializer.Serialize(state);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Kotwica, actor: PriorityLast)).IsSuccess); Assert.Equal(stable, JsonSerializer.Serialize(state));
        var gm = Guid.NewGuid(); state = state with { Members = [new(gm, CampaignRole.GameMaster)] }; var entries = Dualidade.Application.RacialArsenalProjection.Project(state, Encounter(state), gm).Capabilities.Where(c => c.Kind == RacialCapabilityKind.Kotwica).ToArray(); Assert.NotEmpty(entries); Assert.All(entries, c => Assert.False(c.Available));
        Assert.Equal(first, Encounter(state).Pending!.PrimaryRacial);
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 20), new(20, 1)])); Assert.Null(Encounter(state).Pending);
        Assert.Equal(new Position3(1), CombatValidation.Participant(Encounter(state), B).Profile.Position); Assert.Equal(9000, Character(state, PriorityLast).CurrentEnergy); Assert.Equal(0, CombatValidation.Participant(Encounter(state), PriorityLast).ReactionsUsed);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hf2DeclineOrLostAccessLetsTheNextAllyCommit(bool lost)
    {
        var state = Hf2Maneuver(); if (lost) state = state with { Characters = state.Characters.Select(c => c.Id == PriorityFirst ? c with { Sheet = c.Sheet! with { RacialIdentity = new(RacialOrigin.Human, null, null, "Fixture") } } : c).ToList() };
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst)); state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength));
        Assert.Equal(PriorityLast, Encounter(state).Pending!.ReactorId); state = Do(state, Use(RacialCapabilityKind.Kotwica, actor: PriorityLast)); Assert.Null(Encounter(state).Pending);
        Assert.Equal(9000, Character(state, PriorityFirst).CurrentEnergy); Assert.True(Character(state, PriorityLast).CurrentEnergy < 9000);
        Assert.NotNull(Hf2Maneuver().Encounters!.Single().Pending);
    }
}
