using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ArenaExecutionTests;

namespace Dualidade.Tests;

public sealed class ArenaBoundaryTests
{
    [Fact]
    public void WallBlockingEffectDoesNotOpenImpossibleOpportunityWindow()
    {
        var wall = new SpatialEntity("separation", "Parede sintética", new(4, 4.5m), new(6, .2m, 3), Source: "fixture", Public: true);
        var s = SetupArena([wall], Profile(B) with { Position = new(4, 4) });
        s = Execute(s, new(ArenaAction.Move, ActorId: A, Destination: new(8, 5)));
        Assert.Null(Encounter(s).Pending); Assert.Null(s.Arena!.Instance!.Trajectory);
        Assert.Equal(new Position3(8, 5), CombatValidation.Participant(Encounter(s), A).Profile.Position);
        Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "spatial_reaction");
    }
    [Fact]
    public void RawCombatCommandsCannotBypassSpatialPlannerEvenHeadless()
    {
        var s = SetupArena(); var frozen = JsonSerializer.Serialize(s);
        foreach (var c in new[] { new CombatChange(CombatAction.Move, ActorId: A, Destination: new(7, 5)), new CombatChange(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit") })
            Assert.Equal("use_arena_planner", CombatEngine.Apply(s, Guid.NewGuid(), c).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
    [Fact]
    public void MapRevisionIsImmutableAndDynamicWallInvalidatesPriorPlanConsent()
    {
        var s = SetupArena(); var map = s.Arena!.Instance!; var c = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(7, 5)); var before = Plan(s, c);
        Assert.Equal("catalog_revision_conflict", ArenaRules.Admin(s, new(ArenaAction.SaveMap, Reason: "Fixture", Definition: map.Definition with { Name = "Alterada" })).Error);
        var changed = ArenaRules.Admin(s, new(ArenaAction.UpsertEntity, Reason: "Fixture", Entity: SpatialTests.Wall())); Assert.True(changed.IsSuccess, changed.Error);
        var after = Plan(changed.Value!, c); Assert.NotEqual(before.Fingerprint, after.Fingerprint);
        Assert.Equal("spatial_plan_changed", SpatialExecution.Apply(changed.Value!, Guid.NewGuid(), c with { PlanFingerprint = before.Fingerprint }, after, "fixture").Error);
        var removed = ArenaRules.Admin(changed.Value!, new(ArenaAction.RemoveEntity, Reason: "Fixture", EntityId: "wall")); Assert.True(removed.IsSuccess, removed.Error);
        Assert.Equal(before.Path, Plan(removed.Value!, c).Path);
    }
    [Fact]
    public void TeleportNeedsExplicitCostsValidDestinationAndDoesNotOpenOpportunity()
    {
        var s = SetupArena([SpatialTests.Wall()], Profile(B) with { Position = new(2, 5) }); var map = s.Arena!.Instance!;
        var c = new ArenaChange(ArenaAction.Teleport, ActorId: A, Destination: new(8, 5));
        Assert.Equal("spatial_teleport_unavailable", ArenaRules.Plan(s, c, ArenaProjection.Scene(s, A)).Error);
        s = s with { Arena = s.Arena with { Instance = map with { Profiles = map.Profiles.Select(p => p.CharacterId == A ? p with { TeleportRange = 10, TeleportCost = 2, TeleportActionCost = CombatCost.Main } : p).ToArray() } } };
        s = Execute(s, c); Assert.Equal(new Position3(8, 5), CombatValidation.Participant(Encounter(s), A).Profile.Position);
        Assert.Equal(2, Encounter(s).Turn!.MovementSpent); Assert.False(Encounter(s).Turn!.MainAvailable); Assert.Null(Encounter(s).Pending);
        Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "opportunity_attack");
    }
    [Fact]
    public void IntangibilityOnlyBypassesApprovedMovementObstacleAndDoesNotRemoveEffectOcclusion()
    {
        var wall = SpatialTests.Wall() with { Body = new(1, 12, 4) }; var scene = SpatialTests.Scene([wall]); var profile = SpatialTests.Profile() with { IntangibleObstacleIds = ["wall"] };
        Assert.False(SpatialService.Segment(scene, SpatialTests.Profile(), new(1, 5), new(9, 5)));
        Assert.True(SpatialService.Segment(scene with { Tokens = [scene.Tokens[0]] }, profile, new(1, 5), new(9, 5)));
        Assert.False(SpatialService.Ray(scene, scene.Tokens[0], scene.Tokens[1]));
    }
    [Theory]
    [InlineData("grappled")]
    [InlineData("paralyzed")]
    public void ApprovedMentalAttackAlreadyInRangeResolvesWithoutMovementWhileRestricted(string condition)
    {
        var s = SetupArena(); var e = Encounter(s);
        s = s with
        {
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with {
            Attacks = [Attack() with { RequiresBody = false, Attribute = AttributeKind.Intelligence, ReachMetres = 20 }] }, Conditions = [CombatConditions.Normalize(new("hold", condition, "fixture", B, Remaining: 2))] } : p).ToArray() }]
        };
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit");
        var plan = Plan(s, change); Assert.Single(plan.Path); Assert.Equal(0, plan.Cost);
        var position = CombatValidation.Participant(Encounter(s), A).Profile.Position;
        s = Execute(s, change); Assert.Equal("attack", Encounter(s).Pending?.Kind); Assert.Null(s.Arena!.Instance!.Trajectory);
        Assert.True(Encounter(s).Turn!.MainAvailable); Assert.Equal(70, Character(s, B).CurrentHp);
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 12)]));
        Assert.Null(Encounter(s).Pending); Assert.False(Encounter(s).Turn!.MainAvailable); Assert.Equal(30, Character(s, B).CurrentHp);
        Assert.Equal(0, Encounter(s).Turn!.MovementSpent); Assert.Equal(position, CombatValidation.Participant(Encounter(s), A).Profile.Position);
        Assert.DoesNotContain(Encounter(s).Events!, ev => ev.Kind == "spatial_interrupted");
    }
    [Fact]
    public void ZeroMovementFixDoesNotAuthorizeRestrictedMovementOrPhysicalAttack()
    {
        foreach (var requiresBody in new[] { false, true })
        {
            var s = SetupArena(); var e = Encounter(s);
            s = s with
            {
                Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with {
                Profile = p.Profile with { Attacks = [Attack() with { RequiresBody = requiresBody, ReachMetres = requiresBody ? 20 : 1 }] },
                Conditions = [CombatConditions.Normalize(new("hold", requiresBody ? "paralyzed" : "grappled", "fixture", B, Remaining: 2))] } : p).ToArray() }]
            };
            var frozen = JsonSerializer.Serialize(s);
            Assert.Equal("combat_action_impossible", ArenaRules.Plan(s, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"), ArenaProjection.Scene(s, A)).Error);
            Assert.Equal(frozen, JsonSerializer.Serialize(s));
        }
    }
    [Fact]
    public void SecretMetadataChangesDoNotAdvanceObserverRevisionOrChangePlans()
    {
        var s = SetupArena(); s = ArenaProjection.Refresh(s with { Arena = null }, s);
        var map = s.Arena!.Instance!; var secret = new SpatialEntity("secret", "HIDDEN", new(5, 10), new(1, 1, 1), Source: "HIDDEN");
        var hidden = s with { Arena = s.Arena with { Instance = map with { DynamicEntities = [secret], GeometryRevision = 42 } } };
        hidden = ArenaProjection.Refresh(s, hidden);
        Assert.Equal(ArenaProjection.Revision(s, B), ArenaProjection.Revision(hidden, B));
        var c = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(7, 5)); Assert.Equal(Plan(s, c, B).Fingerprint, Plan(hidden, c, B).Fingerprint);
    }
    [Fact]
    public void VisionUsesIndependentVisionFlagAndVolumeHeight()
    {
        var s = SetupArena([SpatialTests.Wall()]); var map = s.Arena!.Instance!;
        s = s with { Arena = s.Arena with { Instance = map with { Profiles = map.Profiles.Select(p => p with { PublicPosition = false, VisionRange = p.CharacterId == A ? 20 : null }).ToArray() } } };
        Assert.DoesNotContain(ArenaProjection.Project(s, B)!.Tokens, t => t.CharacterId == B);
        var transparent = s.Arena!.Instance!.Definition.Entities[0] with { BlocksVision = false };
        var changed = ArenaRules.Admin(s, new(ArenaAction.UpsertEntity, Reason: "Visão transparente de fixture", Entity: transparent)); Assert.True(changed.IsSuccess, changed.Error);
        Assert.Contains(ArenaProjection.Project(changed.Value!, B)!.Tokens, t => t.CharacterId == B);
        Assert.False(SpatialService.Ray(PerceptionService.Scene(changed.Value!, Encounter(changed.Value!)), new(A, new(1, 5), SpatialTests.Body, null), new(B, new(9, 5), SpatialTests.Body, null)));
        var blinded = Do(changed.Value!, new(CombatAction.AddCondition, TargetId: A, Condition: new("blind", "blind", "fixture", Remaining: 2)));
        Assert.DoesNotContain(ArenaProjection.Project(blinded, B)!.Tokens, t => t.CharacterId == B);
    }
}
