using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BastionExpertProtectsOnlyLegitimateAlliesWithinTheInheritedRange(bool allied)
    {
        var state = Both(Ready()); var e = Encounter(state);
        state = state with
        {
            Encounters = [e with { Participants = e.Participants.Select(p => p with
        { Profile = p.Profile with { Team = allied ? "allies" : p.Profile.CharacterId.ToString() } }).ToArray() }]
        };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var before = Character(state, A).CurrentEnergy;
        var protectedResult = CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Bastion));
        Assert.Equal(allied, protectedResult.IsSuccess); Assert.Equal(before, Character(state, A).CurrentEnergy);
        if (allied) Assert.Equal(before - 1000, Character(protectedResult.Value!, A).CurrentEnergy);
    }
}
