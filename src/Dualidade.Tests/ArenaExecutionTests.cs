using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class ArenaExecutionTests
{
    public static CampaignState SetupArena(SpatialEntity[]? entities = null, CombatProfile? b = null)
    {
        var s = Setup(pa: Profile(A, x: 1) with { Position = new(1, 5) }, pb: b ?? Profile(B, x: 9) with { Position = new(9, 5) });
        s = s with { Members = [new(A, CampaignRole.GameMaster), new(B, CampaignRole.Player)], Access = [new(A, B, true)] };
        var definition = new MapDefinition("fixture", "test-1", "Mapa sintético", "fixture", new(new(0), new(12, 12, 8)), new(.5m), entities ?? []);
        var saved = ArenaRules.Admin(s, new(ArenaAction.SaveMap, Reason: "Fixture", Definition: definition)); Assert.True(saved.IsSuccess, saved.Error);
        var opened = ArenaRules.Admin(saved.Value!, new(ArenaAction.OpenMap, Reason: "Fixture", MapId: definition.Id, MapVersion: definition.Version, EncounterId: Encounter(s).Id,
            Profiles: [new(A, SpatialTests.Body, [NavigationMode.Walk, NavigationMode.Fly], "fixture", PublicPosition: true), new(B, SpatialTests.Body, [NavigationMode.Walk], "fixture", PublicPosition: true)]));
        Assert.True(opened.IsSuccess, opened.Error); return opened.Value!;
    }
    public static SpatialPlan Plan(CampaignState s, ArenaChange c, Guid? viewer = null)
    { var p = ArenaRules.Plan(s, c, ArenaProjection.Scene(s, viewer ?? A), ArenaProjection.NavigationKnowledge(s, viewer ?? A)); Assert.True(p.IsSuccess, p.Error); return p.Value!; }
    public static CampaignState Execute(CampaignState s, ArenaChange c, Guid? viewer = null)
    {
        var p = Plan(s, c, viewer); var r = SpatialExecution.Apply(s, Guid.NewGuid(), c with { PlanFingerprint = p.Fingerprint }, p, "fixture");
        Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }
    [Fact]
    public void N001_N006_MoveAndAttackOnlySpendsMovementBeforeTargetReaction()
    {
        var s = SetupArena(); var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit");
        var plan = Plan(s, change); var frozen = JsonSerializer.Serialize(s); Assert.True(plan.CanComplete); Assert.True(plan.Cost > 0);
        s = Execute(s, change); Assert.Equal("attack", Encounter(s).Pending!.Kind); Assert.True(Encounter(s).Turn!.MainAvailable);
        Assert.Equal(70, Character(s, B).CurrentHp); Assert.NotEqual(frozen, JsonSerializer.Serialize(s));
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 12)]));
        Assert.False(Encounter(s).Turn!.MainAvailable); Assert.Equal(30, Character(s, B).CurrentHp);
        var far = SetupArena(); var sheet = Character(far, A); sheet = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! } };
        far = far with { Encounters = [Encounter(far) with { Turn = Encounter(far).Turn! with { MovementSpent = 8 } }] };
        var insufficient = Plan(far, change); Assert.False(insufficient.CanComplete);
        Assert.Equal("insufficient_movement", SpatialExecution.Apply(far, Guid.NewGuid(), change with { PlanFingerprint = insufficient.Fingerprint }, insufficient, "fixture").Error);
        Assert.True(Encounter(far).Turn!.MainAvailable);
        var partial = Execute(far, change with { AllowPartial = true }); Assert.Null(Encounter(partial).Pending); Assert.True(Encounter(partial).Turn!.MainAvailable);
        Assert.DoesNotContain(Encounter(partial).Events!, e => e.Kind == "attack");
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void N007_N008_OpportunityStopsAtBoundaryAndImmobilizationKeepsDamage(bool immobilize)
    {
        var attack = Attack(damage: 1) with { OnHitConditions = immobilize ? [new("hold", "immobilized", "fixture", Remaining: 3)] : [] };
        var s = SetupArena(b: Profile(B, attack) with { Position = new(4, 5) });
        s = Execute(s, new(ArenaAction.Move, ActorId: A, Destination: new(8, 5)));
        Assert.Equal("arena-movement", Encounter(s).Pending!.Kind);
        var position = CombatValidation.Participant(Encounter(s), A).Profile.Position;
        Assert.True(SpatialService.Distance(position, SpatialTests.Body, new(4, 5), SpatialTests.Body) <= 2.00001m); Assert.NotEqual(new Position3(8, 5), position);
        Assert.True(Encounter(s).Turn!.MovementSpent > 0);
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: immobilize ? DefenseChoice.Opportunity : DefenseChoice.None, AttackId: "hit", PhysicalRolls: immobilize ? [new(20, 20)] : null));
        if (immobilize)
        {
            Assert.Null(s.Arena!.Instance!.Trajectory); Assert.True(Character(s, A).CurrentHp < 70); Assert.Equal(position, CombatValidation.Participant(Encounter(s), A).Profile.Position);
        }
        else
        {
            Assert.True(s.Arena!.Instance!.Trajectory!.NeedsConfirmation);
            s = Execute(s, new(ArenaAction.Continue, ActorId: A)); Assert.Null(s.Arena!.Instance!.Trajectory);
            Assert.Equal(new Position3(8, 5), CombatValidation.Participant(Encounter(s), A).Profile.Position);
        }
    }
    [Fact]
    public void N009_TargetMovedDuringReactionNeedsNewConsentAndNeverSpendsInvalidAttack()
    {
        var s = SetupArena(b: Profile(B) with { Position = new(9, 5), OpportunityOnEntry = true });
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"); var original = Plan(s, change);
        s = Execute(s, change); Assert.Equal("arena-movement", Encounter(s).Pending!.Kind);
        var moved = ArenaRules.Admin(s, new(ArenaAction.PlaceToken, Reason: "Deslocamento forçado sintético", ActorId: B, Destination: new(11, 5))); Assert.True(moved.IsSuccess, moved.Error);
        s = Do(moved.Value!, new(CombatAction.React, ActorId: B)); Assert.True(Encounter(s).Turn!.MainAvailable);
        Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "attack");
        var resume = new ArenaChange(ArenaAction.Continue, ActorId: A); var fresh = Plan(s, resume);
        Assert.NotEqual(original.Fingerprint, fresh.Fingerprint);
        Assert.Equal("spatial_plan_changed", SpatialExecution.Apply(s, Guid.NewGuid(), resume with { PlanFingerprint = original.Fingerprint }, fresh, "fixture").Error);
    }
    [Fact]
    public void N010_HiddenObstacleNeverChangesPreviewButExecutionInterruptsWithoutIdentity()
    {
        var wall = SpatialTests.Wall() with { Position = new(4, 5), Public = false, Id = "HIDDEN_WALL", Name = "HIDDEN_NAME", Source = "HIDDEN_SOURCE" };
        var visible = SetupArena(); var hidden = visible with { Arena = visible.Arena! with { Instance = visible.Arena!.Instance! with { DynamicEntities = [wall] } } };
        var c = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(7, 5));
        var first = Plan(visible, c, B); var second = Plan(hidden, c, B); Assert.Equal(first.Fingerprint, second.Fingerprint); Assert.Equal(first.Path, second.Path);
        var before = JsonSerializer.Serialize(ArenaProjection.Project(visible, B)); Assert.Equal(before, JsonSerializer.Serialize(ArenaProjection.Project(hidden, B)));
        var after = Execute(hidden, c, B); Assert.True(CombatValidation.Participant(Encounter(after), A).Profile.Position.X < 3.5m);
        Assert.Null(after.Arena!.Instance!.Trajectory); Assert.True(Encounter(after).Turn!.MainAvailable);
        Assert.Contains(Encounter(after).Events!, e => e.Kind == "spatial_interrupted");
        Assert.DoesNotContain("HIDDEN", JsonSerializer.Serialize(ArenaProjection.Project(after, B)));
    }
    [Fact]
    public void SceneTriggerPausesAndRetainsTypedDamageAndCondition()
    {
        var trap = new SpatialEntity("trap", "Área sintética", new(3, 5), new(1, 2, 2), false, false, false, Public: true, Source: "fixture",
            Trigger: new("trigger", "fixture", new("slow", "slowed", "fixture", Remaining: 3), [new(DamageType.Solar, 5)], Known: true));
        var s = SetupArena([trap]); s = Execute(s, new(ArenaAction.Move, ActorId: A, Destination: new(6, 5)));
        Assert.True(s.Arena!.Instance!.Trajectory!.NeedsConfirmation); Assert.Equal(65, Character(s, A).CurrentHp);
        Assert.Contains(Character(s, A).Resources!.Health!.Parcels!, p => p.Kind == HealthParcelKind.Solar && p.Restrictions.HasFlag(HealingRestriction.NoRegeneration));
        var resumed = Plan(s, new(ArenaAction.Continue, ActorId: A, AllowPartial: true)); Assert.True(resumed.Partial || resumed.CanComplete);
    }
    [Fact]
    public void PublicSheetDoesNotRevealUnlocatedTokenThroughCombatOrMap()
    {
        var s = SetupArena(); var map = s.Arena!.Instance!;
        s = s with { Arena = s.Arena with { Instance = map with { Profiles = map.Profiles.Select(p => p.CharacterId == B ? p with { PublicPosition = false } : p).ToArray() } } };
        Assert.DoesNotContain(ArenaProjection.Project(s, B)!.Tokens, t => t.CharacterId == B);
        Assert.DoesNotContain(CombatProjection.Project(s, B).Single().Participants, p => p.CharacterId == B);
        Assert.Contains(s.Characters, c => c.Id == B && c.CampaignVisible);
    }
}
