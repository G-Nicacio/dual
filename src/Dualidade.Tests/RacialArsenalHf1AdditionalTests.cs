using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void Hf1ManeuverKeepsThePrimaryAttributeChoiceAfterAKotwicaCommitment()
    {
        var state = PriorityFixture(); var e = Encounter(state); var arena = Ready(map: true).Arena!;
        state = state with
        {
            Arena = arena with { Instance = arena.Instance! with { EncounterId = e.Id, Profiles = e.Participants.Select(n => new NavigationProfile(n.Profile.CharacterId, new(1, 1, 2), [NavigationMode.Walk], "Fixture")).ToArray() } },
            Encounters = [e with { Pending = null, Participants = e.Participants.Select(n => n.Profile.CharacterId == A ? n with { Profile = n.Profile with { ManeuverApprovals = [new(ManeuverKind.Push, B, "Fixture")] } } : n).ToArray() }]
        };
        state = Do(state, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Push, Destination: new(3)));
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst)); Assert.Equal(B, Encounter(state).Pending!.ReactorId);
        state = Do(state, Use(RacialCapabilityKind.Kotwica, actor: B)); Assert.Equal(B, Encounter(state).Pending!.ReactorId); var energy = Character(state, B).CurrentEnergy;
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 10), new(20, 10)])); Assert.Null(Encounter(state).Pending);
        Assert.Equal(energy, Character(state, B).CurrentEnergy); Assert.Equal(1, CombatValidation.Participant(Encounter(state), B).ReactionsUsed);
    }
}
public sealed partial class StrahlVariantCombatTests
{
    [Fact]
    public void Hf1AreaVariantAbsorbsBeforeTheIndividualTargetMitigations()
    {
        var state = RacialArsenalTests.Hf1AttachFortress(StrahlCombatTests.Arena(Fixture(StrahlVariantKind.Vernichtungsstrahl)), B, 500);
        var result = FireArea(state, new() { [B] = DefenseChoice.None }, [15]); Assert.True(result.IsSuccess, result.Error); state = result.Value!;
        Assert.Equal(300, Character(state, B).CurrentHp); Assert.Empty(Character(state, B).Resources!.Arsenal!.Active);
        Assert.Equal(Pin.Id, Assert.Single(Character(state, B).Resources!.Health!.Parcels!).Impact!.Source!.DefinitionId);
    }
}
