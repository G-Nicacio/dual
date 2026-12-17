using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatRegressionTests
{
    [Fact]
    public void C009_C010_ProtectionRedirectsInjuryButNotHpAndOverkillUsesPreClampImpact()
    {
        var s = Setup(pa: Profile(A, Attack(damage: 80) with { AnatomyCompatible = true }), pb: Profile(B, x: 1) with
        {
            AnatomyProtection = true,
            Anatomy = [new("head", "Cabeça"), new("left-arm", "Braço")]
        });
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit", RegionId: "head"));
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 17), new(20, 20)]));
        var evt = Encounter(s).Events!.Single(e => e.Kind == "attack");
        Assert.True(evt.AnatomyProtected); Assert.Equal(80, evt.Damage!.Final);
        Assert.Equal(70, evt.Effective); Assert.Equal(10, evt.Overkill);
        Assert.Equal(0, Character(s, B).CurrentHp);
        var regions = Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).Anatomy!;
        Assert.Equal(0, regions.Single(r => r.Id == "head").Severity);
        Assert.Equal(3, regions.Single(r => r.Id == "left-arm").Severity);
    }
    [Fact]
    public void C011_ThirdSuccessReturnsOneAndAlreadyDeadCannotRollBackToLife()
    {
        var s = Setup();
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.Damage, 1000, Origin: "fixture"), Reason: "Fixture")).Value!;
        s = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A ? p with { DeathSuccesses = 2 } : p).ToArray() }] };
        var recovered = Do(s, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 10)]));
        Assert.Equal(1, Character(recovered, A).CurrentHp);
        var deadSheet = Character(s, A); deadSheet = deadSheet with { Resources = deadSheet.Resources! with { Health = deadSheet.Resources!.Health! with { DeathFailures = 3 } } };
        s = s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = deadSheet } : c).ToList() };
        var cursor = Encounter(s).RandomCursor;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(LifeState.Dead, Character(s, A).Resources!.Health!.Life); Assert.Equal(cursor, Encounter(s).RandomCursor);
    }
    [Fact]
    public void ReplayFromSameSeedAndStateIsIdenticalAndBadPhysicalInputIsAtomic()
    {
        var s = Do(Setup(), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var command = Guid.NewGuid(); var reaction = new CombatChange(CombatAction.React, ActorId: B, Defense: DefenseChoice.None);
        var first = CombatEngine.Apply(s, command, reaction); var second = CombatEngine.Apply(s, command, reaction);
        Assert.True(first.IsSuccess, first.Error); Assert.Equal(JsonSerializer.Serialize(first.Value), JsonSerializer.Serialize(second.Value));
        var frozen = JsonSerializer.Serialize(s);
        Assert.False(CombatEngine.Apply(s, command, reaction with { PhysicalRolls = [new(6, 6)] }).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
    [Fact]
    public void ParalyzedAllowsApprovedMentalAttackButStunnedDoesNot()
    {
        var s = Setup(pa: Profile(A, Attack() with { RequiresBody = false, Attribute = AttributeKind.Intelligence }));
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("p", "paralyzed", "fixture", Remaining: 2)));
        var change = new CombatChange(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit");
        Assert.True(CombatEngine.Validate(s, change).IsSuccess);
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("s", "stunned", "fixture", Remaining: 2)));
        Assert.False(CombatEngine.Validate(s, change).IsSuccess);
    }
    [Fact]
    public void PeriodicDamageIsNotNullifiedByDirectOnlyThresholdAndDoesNotDuplicateOnExtraTurn()
    {
        var s = Setup(pa: Profile(A) with { Mitigations = [new("threshold", "fixture", NullBelowAmount: 999)] });
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("bleed", "bleeding", "fixture", Grade: 3, Remaining: 3)));
        s = Do(s, new(CombatAction.ExtraTurn, TargetId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(67, Character(s, A).CurrentHp);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(67, Character(s, A).CurrentHp);
    }
    [Theory]
    [InlineData(DamageType.Physical)]
    [InlineData(DamageType.Cursed)]
    public void DownedPeriodicDamageExpiresWithoutDeathFailuresOrBacklog(DamageType type)
    {
        var state = Setup();
        state = Do(state, new(CombatAction.AddCondition, TargetId: A, Condition: new("dot", "synthetic", "fixture", Remaining: 3, PeriodicHpFraction: .1m, PeriodicType: type)));
        var sheet = Character(state, A); sheet = HealthRules.Damage(sheet, new(HealthAction.Damage, 100, Origin: "Queda sintética"), "fall", 0).Value!;
        state = state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() };
        var session = new CombatSession(state, Encounter(state), Guid.NewGuid(), null);
        var ledger = JsonSerializer.Serialize(sheet.Resources!.Health);
        CombatTurns.Tick(session, TickUnit.TargetTurn, A);
        Assert.Equal(ledger, JsonSerializer.Serialize(session.Sheet(A).Resources!.Health)); Assert.Equal(0, session.Sheet(A).CurrentHp);
        Assert.Equal(2, session.Participant(A).Conditions!.Single().Remaining);
        session.SetSheet(A, sheet with { CurrentHp = 20, Resources = sheet.Resources with { Health = sheet.Resources.Health! with { Life = LifeState.Alive } } });
        CombatTurns.Tick(session, TickUnit.TargetTurn, A);
        Assert.Equal(13, session.Sheet(A).CurrentHp); Assert.Equal(1, session.Participant(A).Conditions!.Single().Remaining);
        session.SetSheet(A, sheet);
        CombatTurns.Tick(session, TickUnit.TargetTurn, A); Assert.Empty(session.Participant(A).Conditions!);
        session.SetSheet(A, sheet with { CurrentHp = 20, Resources = sheet.Resources with { Health = sheet.Resources.Health! with { Life = LifeState.Alive } } });
        CombatTurns.Tick(session, TickUnit.TargetTurn, A); Assert.Equal(20, session.Sheet(A).CurrentHp);
    }
    [Fact]
    public void C014_ActualConquestMakesAllDefenseModesZero()
    {
        var s = Setup();
        s = s with
        {
            Assets = s.Assets! with
            {
                Catalog = (s.Assets!.Catalog ?? new()) with { Properties = [new("armor-class", "test-1", "CA", PropertyType.Number, "CA", [EntityKind.Character], EraseBehavior.DefaultValue, "fixture", DefaultValue: new(Number: 0))] },
                Properties = [new("ca", B.ToString(), EntityKind.Character, "armor-class", "test-1", Value: new(Number: 0))],
                Conquests = [new("conquest", A.ToString(), "ca", "fixture", 0)]
            }
        };
        var session = new CombatSession(s, Encounter(s), Guid.NewGuid(), null);
        Assert.Equal(new DefenseValues(0, 0, 0, 0), CombatAttackResolution.Defenses(session, B));
    }
    [Fact]
    public void ProjectionHidesSeedSecretDieMitigationAndHiddenCombatantsEvenInExportShape()
    {
        var player = Guid.NewGuid(); var s = Setup(pa: Profile(A) with { Source = "PRIVATE_SOURCE", Mitigations = [new("SECRET", "PRIVATE_SOURCE", .5m)] });
        s = s with { Members = [new(player, CampaignRole.Player, "Fixture")], Access = [new(A, player, true)], Characters = s.Characters.Select(c => c with { CampaignVisible = false }).ToList() };
        s = CombatProjection.Refresh(s with { Encounters = [] }, s);
        var projection = CombatProjection.Project(s, player).Single(); var text = JsonSerializer.Serialize(projection);
        Assert.Null(projection.Private); Assert.DoesNotContain(B.ToString(), text); Assert.DoesNotContain("PRIVATE_SOURCE", text);
        Assert.DoesNotContain("fixture-seed", text); Assert.Empty(projection.Profiles.Single().Mitigations!);
        var hidden = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p with { CrimsonRounds = 2 } : p).ToArray() }] };
        hidden = CombatProjection.Refresh(s, hidden); Assert.Equal(projection.Revision, CombatProjection.Project(hidden, player).Single().Revision);
    }
    [Fact]
    public void EndingEncounterAwardsExplicitXpWithoutReloadingBalancesOrHp()
    {
        var s = Setup(); var hp = Character(s, A).CurrentHp; var energy = Character(s, A).CurrentEnergy;
        Assert.Equal("general_experience_retired", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.End, LevelExperience: 400, Reason: "Cliente antigo")).Error);
        s = Do(s, new(CombatAction.End, MasteryExperience: 400, RelevantMasteries: ["long-blades"], Reason: "Aprendizagem autorizada"));
        Assert.True(Encounter(s).Ended); Assert.Equal(0, Character(s, A).Experience); Assert.Equal(400, Character(s, A).Masteries.Single().Experience);
        Assert.Equal(hp, Character(s, A).CurrentHp); Assert.Equal(energy, Character(s, A).CurrentEnergy); Assert.False(Character(s, A).AllocationLocked);
    }
}
