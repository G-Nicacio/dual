using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Theory]
    [InlineData(0, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 3)]
    public void CiszaCountsOnlyCompleteSubsequentOwnNormalTurns(int rank, int turns)
    {
        var state = Do(Ready(rank: rank), Use(RacialCapabilityKind.Cisza));
        Assert.Null(Assert.Single(Character(state, A).Resources!.Arsenal!.Active).ExpiresAt);
        state = Do(state, new(CombatAction.ExtraTurn, TargetId: A));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A)); // activation
        Assert.Equal(turns, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).RemainingOwnTurns);
        Assert.True(Encounter(state).Turn!.Extra);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A)); // extra
        Assert.Equal(turns, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).RemainingOwnTurns);
        for (var i = 0; i < turns; i++)
        {
            state = Do(state, new(CombatAction.EndTurn, ActorId: B));
            state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
            Assert.Single(Character(state, A).Resources!.Arsenal!.Active);
            state = Do(state, new(CombatAction.EndTurn, ActorId: A));
            if (i + 1 < turns) Assert.Equal(turns - i - 1, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).RemainingOwnTurns);
        }
        Assert.Empty(Character(state, A).Resources!.Arsenal!.Active);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public void DoskonaloscBonusUsesExactlyOneActionAndCannotDuplicate(int rank, bool allowed)
    {
        var state = Ready(rank: rank); var stable = JsonSerializer.Serialize(state);
        var command = Use(RacialCapabilityKind.Doskonalosc, new(Pin(RacialCapabilityKind.Doskonalosc), BonusActivation: true));
        var result = CombatEngine.Apply(state, Guid.NewGuid(), command);
        Assert.Equal(allowed, result.IsSuccess); Assert.Equal(stable, JsonSerializer.Serialize(state));
        if (!allowed) return;
        Assert.False(Encounter(result.Value!).Turn!.BonusAvailable);
        Assert.True(Encounter(result.Value!).Turn!.MainAvailable);
        Assert.Equal(Encounter(state).Turn!.MovementRemaining, Encounter(result.Value!).Turn!.MovementRemaining);
        Assert.Equal(7125, Character(result.Value!, A).CurrentEnergy);
        Assert.False(CombatEngine.Apply(result.Value!, Guid.NewGuid(), command).IsSuccess);
    }

    [Fact]
    public void BastionAbsorbsBeforeArmorAndHartowanieWithoutRemitigation()
    {
        var result = CombatMath.Damage([new(DamageType.Physical, 1000)], [], [new("armor", "Fixture", FlatReduction: 100), new("hart", "Fixture", .4m)], 10000, absorption: 400);
        Assert.True(result.IsSuccess, result.Error); Assert.Equal(300, result.Value!.Final);
        Assert.Equal(1000, result.Value.Gross); Assert.Equal(700, result.Value.Prevented);
        Assert.Equal(600, CombatMath.Damage([new(DamageType.Physical, 500), new(DamageType.Cursed, 500)], [], [], 10000, absorption: 400).Value!.Final);
    }

    [Fact]
    public void FortressPersistsAcrossSuccessiveImpactsAndEndsOnlyAtCapacity()
    {
        var state = Both(Ready());
        state = Do(state, Use(RacialCapabilityKind.Bastion, new(Pin(RacialCapabilityKind.Bastion), Fortress: true)));
        Assert.Equal(7000, Character(state, A).CurrentEnergy);
        Assert.Equal(800, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).Integrity);
        var e = Encounter(state); var session = new CombatSession(state, e, Guid.NewGuid(), null);
        Assert.Equal(300, RacialBastionRules.Absorb(session, A, [new(DamageType.Physical, 300)], 1));
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(session.Finish()))!;
        Assert.Equal(500, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).Integrity);
        session = new CombatSession(state, Encounter(state), Guid.NewGuid(), null);
        Assert.Equal(500, RacialBastionRules.Absorb(session, A, [new(DamageType.Physical, 650)], 1));
        Assert.Empty(Character(session.Finish(), A).Resources!.Arsenal!.Active);
    }
}
