using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatRegressionTests
{
    private static CampaignState StruckHead(params AnatomyRegion[] others)
    {
        var s = Setup(pa: Profile(A, Attack(damage: 80) with { AnatomyCompatible = true }), pb: Profile(B, x: 1) with
        { Anatomy = [new("head", "Cabeça"), .. others] });
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit", RegionId: "head"));
        return Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 17)]));
    }
    private static AnatomyRegion[] Limbs => [new("torso", "Tronco"), new("left-arm", "Braço esquerdo"), new("right-leg", "Perna direita")];
    private static CombatChange Protect(CampaignState s, string? limb, int? roll) => new(CombatAction.ResolveAnatomyProtection, ActorId: B, RegionId: limb,
        PhysicalRolls: roll is { } value ? [new(20, value)] : null, AnatomyWindowId: Encounter(s).AnatomyProtections![0].Id);
    private static AnatomyRegion Region(CampaignState s, string id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).Anatomy!.Single(r => r.Id == id);

    [Fact]
    public void C009_C010_ProtectionWaitsForTheChosenLimbAndNeverChangesHp()
    {
        var s = StruckHead(Limbs);
        var evt = Encounter(s).Events!.Single(e => e.Kind == "attack");
        Assert.Equal(80, evt.Damage!.Final); Assert.Equal(70, evt.Effective); Assert.Equal(10, evt.Overkill);
        Assert.Equal(0, Character(s, B).CurrentHp); Assert.Equal(0, Region(s, "head").Severity); // ferimento ainda em aberto
        Assert.False(TableRules.SafeBoundary(s));
        Assert.Equal("anatomy_protection_pending", CombatEngine.Validate(s, new(CombatAction.EndTurn, ActorId: A)).Error);
        Assert.Equal("invalid_protection_region", CombatEngine.Validate(s, Protect(s, "torso", null)).Error); // tronco nunca é escudo
        Assert.Equal("anatomy_protection_unavailable", CombatEngine.Validate(s, Protect(s, "right-leg", null) with { ActorId = A }).Error);
        var reactions = Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed;
        s = Do(s, Protect(s, "right-leg", 20));
        Assert.Equal(0, Region(s, "head").Severity); Assert.Equal(0, Region(s, "left-arm").Severity); // não é mais o primeiro da lista
        Assert.Equal(3, Region(s, "right-leg").Severity); Assert.False(Region(s, "right-leg").Functional);
        Assert.Equal(0, Character(s, B).CurrentHp); Assert.Null(Encounter(s).AnatomyProtections);
        Assert.Equal(reactions, Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Contains(Encounter(s).Events!, e => e.Kind == "anatomy_protected" && e.AnatomyProtected && e.RegionId == "right-leg");
    }
    [Fact]
    public void ProtectionCanFailBeDeclinedAndTiesGoToTheDefender()
    {
        var open = StruckHead(Limbs); var w = Encounter(open).AnatomyProtections![0];
        var needed = (int)(w.Difficulty - w.Bonus); Assert.InRange(needed, 2, 20);
        var tie = Do(open, Protect(open, "left-arm", needed)); Assert.Equal(3, Region(tie, "left-arm").Severity); Assert.Equal(0, Region(tie, "head").Severity);
        var failed = Do(open, Protect(open, "left-arm", needed - 1)); Assert.Equal(0, Region(failed, "left-arm").Severity); Assert.Equal(3, Region(failed, "head").Severity);
        var cursor = Encounter(open).RandomCursor;
        var declined = Do(open, Protect(open, null, null)); Assert.Equal(3, Region(declined, "head").Severity); Assert.Equal(cursor, Encounter(declined).RandomCursor);
        Assert.False(CombatEngine.Apply(open, Guid.NewGuid(), Protect(open, null, 20)).IsSuccess); // recusar não rola dado
    }
    [Fact]
    public void WoundIsImmediateWithoutLimbWithoutSeriousInjuryOrWhenDisabled()
    {
        var noLimb = StruckHead(new AnatomyRegion("torso", "Tronco"), new("left-arm", "Braço", Functional: false, Severity: 2));
        Assert.Null(Encounter(noLimb).AnatomyProtections); Assert.Equal(3, Region(noLimb, "head").Severity);
        var light = Setup(pa: Profile(A, Attack(damage: 10) with { AnatomyCompatible = true }), pb: Profile(B, x: 1) with { Anatomy = [new("head", "Cabeça"), .. Limbs] });
        light = Do(light, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit", RegionId: "head"));
        light = Do(light, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 17)]));
        Assert.Null(Encounter(light).AnatomyProtections); Assert.Equal(0, Region(light, "head").Severity);
    }
    [Fact]
    public void PenetratingHitWoundsBothAndWorseConditionPrevails()
    {
        var s = Setup(pa: Profile(A, Attack(damage: 80) with { AnatomyCompatible = true, PenetratesProtection = true }), pb: Profile(B, x: 1) with { Anatomy = [new("head", "Cabeça"), new("left-arm", "Braço", Severity: 1)] });
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit", RegionId: "head"));
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 17)]));
        s = Do(s, Protect(s, "left-arm", 20));
        Assert.Equal(3, Region(s, "head").Severity); Assert.Equal(3, Region(s, "left-arm").Severity);
        Assert.Equal(2, Character(s, B).Resources!.Health!.Injuries!.Count(i => i.Condition == "destruída"));
    }
    [Fact]
    public void C011_ThirdSuccessReturnsOneAndAlreadyDeadCannotRollBackToLife()
    {
        var s = SurvivalRulesTests.Survivors(Setup());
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
    public void EndingEncounterNeverAwardsXpNorReloadsBalancesOrHp()
    {
        var s = Setup(); var hp = Character(s, A).CurrentHp; var energy = Character(s, A).CurrentEnergy;
        Assert.Equal("general_experience_retired", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.End, LevelExperience: 400, Reason: "Cliente antigo")).Error);
        Assert.Equal("combat_experience_retired", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.End, MasteryExperience: 400, RelevantMasteries: ["long-blades"], Reason: "Cliente antigo")).Error);
        var masteries = JsonSerializer.Serialize(Character(s, A).Masteries);
        s = Do(s, new(CombatAction.End, Reason: "Fim"));
        Assert.True(Encounter(s).Ended); Assert.Equal(0, Character(s, A).Experience); Assert.Equal(masteries, JsonSerializer.Serialize(Character(s, A).Masteries));
        Assert.Equal(hp, Character(s, A).CurrentHp); Assert.Equal(energy, Character(s, A).CurrentEnergy); Assert.False(Character(s, A).AllocationLocked);
    }
}
