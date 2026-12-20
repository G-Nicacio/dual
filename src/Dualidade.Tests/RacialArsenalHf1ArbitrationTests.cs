using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void Hf1UndefinedFlatMitigationDistributionCannotChargeAConventionalBastionReaction()
    {
        var state = Both(Ready()); var e = Encounter(state);
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [Attack() with { FixedDamage = [new(DamageType.Physical, 600), new(DamageType.Cursed, 400)] }] } } : p with { Profile = p.Profile with { Mitigations = [new("flat", "Fixture", FlatReduction: 100)] } }).ToArray() }] };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")); var stable = JsonSerializer.Serialize(state);
        var result = CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Bastion, actor: B)); Assert.False(result.IsSuccess); Assert.Equal("flat_mitigation_distribution_requires_arbitration", result.Error); Assert.Equal(stable, JsonSerializer.Serialize(state));
    }
}
