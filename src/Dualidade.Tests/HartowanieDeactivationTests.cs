using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class HartowanieLifecycleTests
{
    [Fact]
    public void VoluntaryEndIsFreeEvenAfterBothActionsAndStopsFutureMaintenance()
    {
        var active = Do(ApprovedHartowanie(), new(CombatAction.ActivateHartowanie, ActorId: A));
        active = active with { Encounters = [Encounter(active) with { Turn = Encounter(active).Turn! with { MainAvailable = false } }] };
        var before = JsonSerializer.Serialize(active);
        var change = new CombatChange(CombatAction.DeactivateHartowanie, ActorId: A);
        Assert.True(CombatEngine.Validate(active, change).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(active));
        var ended = Do(active, change);
        Assert.Null(Stored(ended));
        Assert.Single(HartowanieCombatRules.Mitigations(active, Encounter(active), A, true).Value!);
        Assert.Empty(HartowanieCombatRules.Mitigations(ended, Encounter(ended), A, true).Value!);
        Assert.Equal(750m, Character(ended, A).CurrentEnergy);
        Assert.Equal(JsonSerializer.Serialize(Character(active, A)), JsonSerializer.Serialize(Character(ended, A)));
        Assert.Equal(Encounter(active).Turn, Encounter(ended).Turn);
        Assert.Equal(Encounter(active).RandomCursor, Encounter(ended).RandomCursor);
        Assert.Equal("hartowanie_voluntary_end", Assert.Single(Encounter(ended).Events!, e => e.Kind == "hartowanie_ended").Message);
        Assert.False(CombatEngine.Apply(ended, Guid.NewGuid(), change).IsSuccess);
        Assert.True(CombatProjection.Project(ended, A).Single().Participants.Single(p => p.CharacterId == A).HartowanieActive == false);
        Assert.DoesNotContain("hartowanie_ended", JsonSerializer.Serialize(CombatProjection.Project(ended, B)));
        ended = EndRound(EndRound(ended));
        Assert.Equal(750m, Character(ended, A).CurrentEnergy);
        Assert.DoesNotContain(Encounter(ended).Events!, e => e.Kind == "hartowanie_upkeep");
    }

    [Fact]
    public void VoluntaryEndRejectsOtherTurnPendingResolutionAndForgedPayload()
    {
        var active = Do(ApprovedHartowanie(), new(CombatAction.ActivateHartowanie, ActorId: A));
        var change = new CombatChange(CombatAction.DeactivateHartowanie, ActorId: A);
        var next = Do(active, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal("not_your_turn", CombatEngine.Apply(next, Guid.NewGuid(), change).Error);
        var pending = Do(active, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        Assert.NotNull(Encounter(pending).Pending);
        Assert.Equal("combat_resolution_pending", CombatEngine.Apply(pending, Guid.NewGuid(), change).Error);
        Assert.Equal("invalid_combat_command", CombatEngine.Apply(active, Guid.NewGuid(), change with { TargetId = B }).Error);
        Assert.Equal("invalid_combat_command", CombatEngine.Apply(active, Guid.NewGuid(), change with { PhysicalRolls = [new(20, 20)] }).Error);
        Assert.NotNull(Stored(active));
    }

    [Fact]
    public void VoluntaryEndBeforeActingDoesNotMarkTheNewTurnActed()
    {
        var active = EndRound(Do(ApprovedHartowanie(), new(CombatAction.ActivateHartowanie, ActorId: A)));
        Assert.False(Encounter(active).Turn!.Acted);
        var ended = Do(active, new(CombatAction.DeactivateHartowanie, ActorId: A));
        Assert.Equal(Encounter(active).Turn, Encounter(ended).Turn);
        Assert.Equal(JsonSerializer.Serialize(Character(active, A).Resources), JsonSerializer.Serialize(Character(ended, A).Resources));
    }
}
