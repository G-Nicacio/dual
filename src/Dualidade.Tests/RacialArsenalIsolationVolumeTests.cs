using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void KlatkaMaintenanceFollowsTheEncounterClockWithoutRoundingItsOriginToTenSeconds()
    {
        var state = KlatkaDefinition(Ready(map: true));
        state = state with { Timeline = state.Timeline! with { Seconds = 7.5m } };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var effect = Assert.Single(state.Timeline!.Effects!); Assert.Equal(27.5m, effect.NextMaintenanceAt);
        Assert.True(RacialArsenalExecution.Matches(state, effect));
        var partial = ResourceTime.Advance(state, 17.5m, Guid.NewGuid()); Assert.True(partial.IsSuccess, partial.Error);
        Assert.Equal(5875, Character(partial.Value!, A).CurrentEnergy);
        var full = ResourceTime.Advance(partial.Value!, 27.5m, Guid.NewGuid()); Assert.True(full.IsSuccess, full.Error);
        Assert.Equal(5500, Character(full.Value!, A).CurrentEnergy);
    }
    [Fact]
    public void KlatkaTechnicalThicknessNeverExtendsTheUsefulAmbientIsolationVolume()
    {
        var state = KlatkaDefinition(Ready(map: true));
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var isolation = Assert.Single(Character(state, A).Resources!.AmbientIsolation!);
        Assert.Equal(new Position3(0), isolation.Position); Assert.Equal(new BodyDimensions(6, 6, 6), isolation.Body);
        Assert.True(RacialCapabilityRules.InsideBoundary(isolation.Position, isolation.Body, new(2.99m)));
        Assert.False(RacialCapabilityRules.InsideBoundary(isolation.Position, isolation.Body, new(3.05m)));
    }
}
