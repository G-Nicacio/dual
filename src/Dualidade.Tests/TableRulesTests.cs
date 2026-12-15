using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ArenaExecutionTests;

namespace Dualidade.Tests;

public sealed class TableRulesTests
{
    private static CampaignState Table(CampaignState s, TableAction action) { var result = TableRules.Apply(s, Guid.NewGuid(), new(action, "Fixture")); Assert.True(result.IsSuccess, result.Error); return result.Value!; }
    [Fact]
    public void PausePreservesPendingAttackAndBlocksCostsClockAndNavigationUntilResume()
    {
        var s = Execute(SetupArena(), new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"));
        var pending = JsonSerializer.Serialize(Encounter(s).Pending); var cursor = Encounter(s).RandomCursor; var seconds = s.Timeline!.Seconds; var movement = Encounter(s).Turn!.MovementSpent;
        s = Table(s, TableAction.Pause); var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("session_paused", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B)).Error);
        Assert.Equal("session_paused", ArenaRules.Plan(s, new(ArenaAction.Move, ActorId: A, Destination: new(7, 5)), ArenaProjection.Scene(s, A)).Error);
        Assert.Equal("session_paused", ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 100, Reason: "Fixture")).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s)); Assert.False(TableRules.SafeBoundary(s));
        s = Table(s, TableAction.Resume); Assert.Equal(pending, JsonSerializer.Serialize(Encounter(s).Pending)); Assert.Equal(cursor, Encounter(s).RandomCursor);
        Assert.Equal(seconds, s.Timeline!.Seconds); Assert.Equal(movement, Encounter(s).Turn!.MovementSpent);
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 12)])); Assert.Equal(30, Character(s, B).CurrentHp);
    }
    [Fact]
    public void MigrationIsExplicitSafeAndPreservesSpentResourcesPositionsAndInitiative()
    {
        var s = SetupArena(); var old = Encounter(s);
        s = s with { Encounters = [old with { Turn = old.Turn! with { MovementSpent = 3, MainAvailable = false }, Participants = old.Participants.Select(p => p with { ReactionsUsed = 1 }).ToArray() }] };
        var profiles = Encounter(s).Participants.Select(p => p.Profile with { Position = new(999, 999), Attacks = [Attack() with { Version = "fixture-2", ReachMetres = 20, FixedDamage = [new(DamageType.Physical, 5)] }] }).ToArray();
        var c = new TableChange(TableAction.MigrateEncounter, "Aprovação excepcional sintética", EncounterId: old.Id, RuleVersion: CombatEngine.Version, Profiles: profiles);
        Assert.Equal("pause_at_safe_boundary", TableRules.Apply(s, Guid.NewGuid(), c).Error); s = Table(s, TableAction.Pause); var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("unsupported_rules_version", TableRules.Apply(s, Guid.NewGuid(), c with { RuleVersion = "unknown" }).Error); Assert.Equal(frozen, JsonSerializer.Serialize(s));
        var changed = TableRules.Apply(s, Guid.NewGuid(), c); Assert.True(changed.IsSuccess, changed.Error); var next = changed.Value!;
        Assert.Equal(3, Encounter(next).Turn!.MovementSpent); Assert.False(Encounter(next).Turn!.MainAvailable); Assert.Equal(old.Order, Encounter(next).Order);
        Assert.Equal(JsonSerializer.Serialize(s.Characters), JsonSerializer.Serialize(next.Characters)); Assert.Equal(Encounter(s).RandomCursor, Encounter(next).RandomCursor);
        Assert.All(Encounter(next).Participants, p => { Assert.Equal(1, p.ReactionsUsed); Assert.Equal(old.Participants.Single(n => n.Profile.CharacterId == p.Profile.CharacterId).Profile.Position, p.Profile.Position); Assert.Equal("fixture-2", p.Profile.Attacks.Single().Version); });
        Assert.Contains(Encounter(next).Events!, e => e.Kind == "rules_migrated");
    }
    [Fact]
    public void ProjectionSequenceOnlyAdvancesForVisibleChangesAndResetsOnNewSubscription()
    {
        var s = SetupArena(); var stream = new ProjectionStream("subscription-1"); var initial = AccessPolicy.Project(s, B)!;
        var first = stream.Next(initial)!; Assert.True(first.Reset); Assert.Equal(0, first.Sequence); Assert.Empty(first.Events);
        var hidden = s with { Characters = s.Characters.Select(c => c with { GmNotes = "PRIVATE_CHANGE" }).ToList(), Revision = 99 };
        Assert.Null(stream.Next(AccessPolicy.Project(hidden, B)!));
        var paused = stream.Next(AccessPolicy.Project(Table(s, TableAction.Pause), B)!)!;
        Assert.False(paused.Reset); Assert.Equal(1, paused.Sequence); Assert.Equal(1, Assert.Single(paused.Events).Sequence); Assert.DoesNotContain("PRIVATE_CHANGE", JsonSerializer.Serialize(paused));
        Assert.Null(stream.Next(paused.Snapshot)); var reconnect = new ProjectionStream("subscription-2").Next(paused.Snapshot)!;
        Assert.True(reconnect.Reset); Assert.Equal(0, reconnect.Sequence); Assert.Equal(paused.Snapshot, reconnect.Snapshot);
    }
    [Fact]
    public void CorrectingGameplayKeepsAuthorizationAuditAndRandomCursorWhileRestoringPositionsAndHealth()
    {
        var saved = SetupArena(); var live = Execute(saved, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"));
        live = Do(live, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 12)])); live = Table(live, TableAction.Pause);
        live = live with { Access = [], Revision = 50 }; var cursor = Encounter(live).RandomCursor; var eventCount = Encounter(live).Events!.Length;
        var fixedState = TableRules.Restore(live, saved, Guid.NewGuid(), [Guid.NewGuid()], "Fixture de correção");
        Assert.Empty(fixedState.Access); Assert.Equal(50, fixedState.Revision); Assert.Equal(live.Audit, fixedState.Audit); Assert.True(fixedState.Table!.Paused);
        Assert.Equal(70, Character(fixedState, B).CurrentHp); Assert.True(Encounter(fixedState).Turn!.MainAvailable); Assert.Equal(0, Encounter(fixedState).Turn!.MovementSpent);
        Assert.Equal(saved.Encounters![0].Participants[0].Profile.Position, Encounter(fixedState).Participants[0].Profile.Position);
        Assert.Equal(cursor, Encounter(fixedState).RandomCursor); Assert.Equal(eventCount + 1, Encounter(fixedState).Events!.Length); Assert.Single(fixedState.Table.Corrections!);
        Assert.Null(AccessPolicy.Project(fixedState, B)!.Table!.Corrections);
    }
}
