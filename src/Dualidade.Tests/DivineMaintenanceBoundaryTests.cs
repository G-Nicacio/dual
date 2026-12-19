using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class HartowanieLifecycleTests
{
    private static CampaignState DivinePair(decimal energy)
    {
        var s = TrwanieLifecycleTests.Ready();
        var hDefinition = Definition with { Visibility = AssetVisibility.Controller };
        var sheet = Character(s, A);
        s = WithActor(s, x => x with
        {
            Masteries = [.. x.Masteries, new(MasteryId, 5, 0)],
            Resources = x.Resources! with { Policies = [.. sheet.Resources!.Policies!, .. Character(Ready(), A).Resources!.Policies!.Select(p => p with { KnownToController = true })] }
        });
        s = s with
        {
            Assets = s.Assets! with { Catalog = new(Manifestations: [TrwanieLifecycleTests.Definition, hDefinition]), Scopes = [new(Encounter(s).ScopeId!, 0, null, [TrwanieLifecycleTests.Pin, Pin])] },
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Hartowanie = Pin } } : p).ToArray() }]
        };
        s = ActivateStored(s);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        s = Do(s, new(CombatAction.ActivateReactiveTrwanie, ActorId: A, TrwanieWindowId: Encounter(s).Pending!.Plan.Id));
        s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 1)]));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(2, Encounter(s).Round);
        s = WithActor(s, x => TrwanieTests.Hit(x, 200) with { CurrentEnergy = energy });
        return Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("boundary-marker", "prone", "Fixture", Remaining: 3, Unit: TickUnit.GlobalRound)));
    }

    private static CombatChange DivineChoice(CampaignState s, DivineMaintenancePriority priority) => new(CombatAction.ChooseDivineMaintenance,
        EncounterId: Encounter(s).Id, ActorId: A, DivineMaintenanceId: Encounter(s).DivineMaintenance!.Id, DivineMaintenancePriority: priority);

    [Theory]
    [InlineData(475, 0, true, true)]
    [InlineData(50, 50, false, false)]
    public void DivineBoundaryAutomaticallySettlesBothOrNeither(int energy, int balance, bool hart, bool trwanie)
    {
        var s = EndRound(DivinePair(energy));
        Assert.Null(Encounter(s).DivineMaintenance); Assert.Equal(3, Encounter(s).Round);
        Assert.Equal(balance, Character(s, A).CurrentEnergy);
        Assert.Equal(hart, Stored(s) is not null); Assert.Equal(trwanie, Encounter(s).Participants[0].Trwanie is not null);
        Assert.Equal(trwanie ? 600 : 400, Character(s, A).CurrentHp);
        Assert.Equal(20, s.Timeline!.Seconds);
    }

    [Theory]
    [InlineData(400, DivineMaintenancePriority.Hartowanie, 325, 400)]
    [InlineData(400, DivineMaintenancePriority.Trwanie, 0, 600)]
    [InlineData(100, DivineMaintenancePriority.Hartowanie, 25, 400)]
    public void DivineBoundaryChoicePersistsAndResumesWithoutRepeatingTicks(int energy, DivineMaintenancePriority priority, int balance, int hp)
    {
        var s = EndRound(DivinePair(energy)); var e = Encounter(s); var pending = Assert.IsType<DivineMaintenanceDecision>(e.DivineMaintenance);
        Assert.True(e.RoundDue); Assert.Null(e.Turn); Assert.Equal(2, e.Round); Assert.Equal(20, s.Timeline!.Seconds);
        Assert.Equal(energy, Character(s, A).CurrentEnergy); Assert.Equal(600, Character(s, A).CurrentHp);
        Assert.Equal(2, Assert.Single(e.Participants[0].Conditions!, c => c.Id == "boundary-marker").Remaining);
        Assert.Equal(75, pending.Offer.HartowanieCost); Assert.Equal(400, pending.Offer.TrwanieCost);
        var restored = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        var c = DivineChoice(restored, priority); var before = JsonSerializer.Serialize(restored);
        Assert.True(CombatEngine.Validate(restored, c).IsSuccess);
        Assert.False(CombatEngine.Validate(restored, c with { ActorId = B }).IsSuccess);
        Assert.False(CombatEngine.Validate(restored, c with { DivineMaintenanceId = "old" }).IsSuccess);
        Assert.False(CombatEngine.Validate(restored, c with { PhysicalRolls = [new(20, 20)] }).IsSuccess);
        Assert.False(CombatEngine.Validate(restored, new(CombatAction.ContinueRound)).IsSuccess);
        if (energy < 400) Assert.False(CombatEngine.Validate(restored, DivineChoice(restored, DivineMaintenancePriority.Trwanie)).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(restored));
        s = Do(restored, c); e = Encounter(s);
        Assert.Null(e.DivineMaintenance); Assert.False(e.RoundDue); Assert.Equal(3, e.Round); Assert.Equal(A, e.Turn!.CharacterId);
        Assert.Equal(20, s.Timeline!.Seconds); Assert.Equal(balance, Character(s, A).CurrentEnergy); Assert.Equal(hp, Character(s, A).CurrentHp);
        Assert.Equal(2, Assert.Single(e.Participants[0].Conditions!, c => c.Id == "boundary-marker").Remaining);
        Assert.Equal(priority == DivineMaintenancePriority.Hartowanie, Stored(s) is not null);
        Assert.Equal(priority == DivineMaintenancePriority.Trwanie, e.Participants[0].Trwanie is not null);
        Assert.Equal(priority == DivineMaintenancePriority.Hartowanie ? 1 : 0, (Character(s, A).Resources!.Health!.TrwanieSettlements ?? []).Length);
        Assert.False(CombatEngine.Validate(s, c).IsSuccess);
    }

    [Fact]
    public void DivineBoundaryProjectionOnlyShowsDecisionToAuthorizedControllerAndGm()
    {
        var s = EndRound(DivinePair(400)); var gm = Guid.NewGuid(); var owner = Guid.NewGuid(); var other = Guid.NewGuid();
        s = s with { Members = [new(gm, CampaignRole.GameMaster), new(owner, CampaignRole.Player), new(other, CampaignRole.Player)], Access = [new(A, owner, true), new(B, other, true)] };
        Assert.NotNull(CombatProjection.Project(s, gm).Single().DivineMaintenance);
        Assert.NotNull(CombatProjection.Project(s, owner).Single().DivineMaintenance);
        Assert.Null(CombatProjection.Project(s, other).Single().DivineMaintenance);
        s = s with { Access = [new(B, other, true)] };
        Assert.Null(CombatProjection.Project(s, owner).Single().DivineMaintenance);
    }
}
