using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ArenaExecutionTests;

namespace Dualidade.Tests;

public sealed class ArenaOpportunityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpportunityOnlyAcceptsAttacksThatCrossedTheirOwnReachAfterSnapshotRestore(bool reverseAttacks)
    {
        var attacks = new[] { Attack("dagger", 1) with { ReachMetres = 2 }, Attack("spear", 10) with { ReachMetres = 4 }, Attack("second-dagger", 1) with { ReachMetres = 2 } };
        if (reverseAttacks) Array.Reverse(attacks);
        var s = SetupArena(b: Profile(B) with { Position = new(5, 5), Attacks = attacks });
        var placed = ArenaRules.Admin(s, new(ArenaAction.PlaceToken, Reason: "Fixture", ActorId: A, Destination: new(3, 5)));
        Assert.True(placed.IsSuccess, placed.Error);
        s = Execute(placed.Value!, new(ArenaAction.Move, ActorId: A, Destination: new(2, 5)));
        Assert.Equal("arena-movement", Encounter(s).Pending?.Kind);
        // A mesma serialização usada pelo snapshot precisa conservar a restrição da janela.
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        Assert.Equal(new[] { "dagger", "second-dagger" }, Encounter(s).Pending!.EligibleAttackIds);
        Assert.Equal(new[] { "dagger", "second-dagger" }, CombatProjection.Project(s, A).Single().Reaction!.EligibleAttackIds);
        Assert.Null(CombatProjection.Project(s, B).Single().Reaction);
        Assert.True(CombatValidation.Attack(s, Encounter(s), new("check", B, A, "spear"), true).IsSuccess);
        var frozen = JsonSerializer.Serialize(s);
        var invalid = CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "spear", PhysicalRolls: [new(20, 12)]));
        Assert.Equal("combat_attack_unavailable", invalid.Error); Assert.Equal(frozen, JsonSerializer.Serialize(s));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "dagger", PhysicalRolls: [new(20, 12)]));
        Assert.Null(Encounter(s).Pending); Assert.Equal(69, Character(s, A).CurrentHp);
        Assert.Equal(1, CombatValidation.Participant(Encounter(s), B).ReactionsUsed);
        Assert.True(s.Arena!.Instance!.Trajectory!.NeedsConfirmation);
    }

    [Fact]
    public void OpportunityProjectionPreservesKnowledgeAndRevalidatesTheTriggeredAttack()
    {
        var s = SetupArena(b: Profile(B) with { Position = new(5, 5), Attacks = [Attack("known", 1), Attack("secret", 1) with { KnownToController = false }] });
        var placed = ArenaRules.Admin(s, new(ArenaAction.PlaceToken, Reason: "Fixture", ActorId: A, Destination: new(3, 5)));
        s = Execute(placed.Value!, new(ArenaAction.Move, ActorId: A, Destination: new(2, 5)));
        s = s with { Access = [.. s.Access, new(B, B, true)] };
        Assert.Equal(new[] { "known", "secret" }, Encounter(s).Pending!.EligibleAttackIds);
        Assert.Equal(new[] { "known" }, CombatProjection.Project(s, B).Single().Reaction!.EligibleAttackIds);
        var restricted = Do(s, new(CombatAction.AddCondition, TargetId: B, Condition: new("hold", "paralyzed", "fixture", Remaining: 2)));
        Assert.Empty(CombatProjection.Project(restricted, B).Single().Reaction!.EligibleAttackIds!);
        Assert.Equal(new[] { DefenseChoice.None }, CombatProjection.Project(restricted, B).Single().Reaction!.Choices);
        Assert.False(CombatEngine.Apply(restricted, Guid.NewGuid(), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "known")).IsSuccess);
    }

    [Fact]
    public void LegacyArenaWindowWithoutTriggerEvidenceCanBeDeclinedButCannotChooseAnArbitraryAttack()
    {
        var s = SetupArena(b: Profile(B) with { Position = new(5, 5) });
        var placed = ArenaRules.Admin(s, new(ArenaAction.PlaceToken, Reason: "Fixture", ActorId: A, Destination: new(3, 5)));
        s = Execute(placed.Value!, new(ArenaAction.Move, ActorId: A, Destination: new(2, 5)));
        var e = Encounter(s); s = s with { Encounters = [e with { Pending = e.Pending! with { EligibleAttackIds = null } }] };
        Assert.Equal(new[] { DefenseChoice.None }, CombatProjection.Project(s, A).Single().Reaction!.Choices);
        Assert.Equal("combat_attack_unavailable", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "hit")).Error);
        s = Do(s, new(CombatAction.React, ActorId: B));
        Assert.Null(Encounter(s).Pending); Assert.True(s.Arena!.Instance!.Trajectory!.NeedsConfirmation);
    }
}
