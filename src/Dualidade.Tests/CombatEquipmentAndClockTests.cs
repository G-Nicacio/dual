using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatEquipmentAndClockTests
{
    [Fact]
    public void SlowingDuringTurnChangesRemainingMovementAndCannotBeBypassedBySplitMoves()
    {
        var s = Setup(pb: Profile(B, x: 50));
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("slow", "slowed", "fixture", Remaining: 3)));
        Assert.Equal(4.5m, Encounter(s).Turn!.MovementRemaining);
        s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(2))); Assert.Equal(2.5m, Encounter(s).Turn!.MovementRemaining);
        Assert.Equal("insufficient_movement", CombatEngine.Validate(s, new(CombatAction.Move, ActorId: A, Destination: new(5))).Error);
        s = Do(s, new(CombatAction.RemoveCondition, TargetId: A, ConditionId: "slow")); Assert.Equal(7, Encounter(s).Turn!.MovementRemaining);
        s = Do(s, new(CombatAction.Dash, ActorId: A)); Assert.Equal(16, Encounter(s).Turn!.MovementRemaining);
    }
    [Fact]
    public void WeaponProfileResolvesCatalogDiceWithoutDuplicatingInputAndPinsActualMastery()
    {
        var s = WithWeapon(Setup()); var sheet = Character(s, B) with { Masteries = [new("swords", 2, 0)] };
        s = s with { Characters = s.Characters.Select(c => c.Id == B ? c with { Sheet = sheet } : c).ToList() };
        var profiles = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p.Profile with { Attacks = [Attack() with { WeaponId = "piece", Dice = [], FixedDamage = [], AccuracyBonus = 999, MasteryRank = 5, ReachMetres = 999 }] } : p.Profile).ToArray();
        var frozen = JsonSerializer.Serialize(s); var result = CombatValidation.Profiles(s, profiles);
        Assert.True(result.IsSuccess, result.Error); var attack = result.Value!.Single(p => p.CharacterId == B).Attacks.Single();
        Assert.Equal([new DiceTerm(3, 6)], attack.Dice); Assert.Equal(2, attack.MasteryRank); Assert.Equal(2, attack.ReachMetres); Assert.Equal(0, attack.AccuracyBonus);
        Assert.Empty(attack.FixedDamage!); Assert.Equal("fixture", attack.Source); Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
    private static CampaignState WithWeapon(CampaignState s)
    {
        var model = new ItemModel("sword", "test-1", "Espada sintética", ItemKind.Weapon, "fixture", true, WeightKg: 30, MaximumIntegrity: 100,
            Weapon: new("swords", [new(1, 6)], [AttributeKind.Strength], 2, 1));
        return s with
        {
            Assets = s.Assets! with { Catalog = new(Items: [model]), Items = [new("piece", "sword", "test-1", "Peça", B, "mão", null, 100, WeightKg: 30)] },
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Attacks = [Attack() with { WeaponId = "piece" }] } } : p with { Profile = p.Profile with { ManeuverApprovals = [new(ManeuverKind.Disarm, B, "Compatibilidade aprovada")] } }).ToArray() }]
        };
    }
    [Fact]
    public void DisarmDropsIndividualWeaponRemovesLoadAndPreventsAttackWithoutRolling()
    {
        var s = WithWeapon(Setup()); Assert.Equal(4.5m, CombatMovement.Maximum(s, Encounter(s), B));
        s = Do(s, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Disarm));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Precision, PhysicalRolls: [new(20, 20), new(20, 1)]));
        Assert.Equal("chão", s.Assets!.Items!.Single().Position); Assert.Equal(9, CombatMovement.Maximum(s, Encounter(s), B));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("combat_equipment_unavailable", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit")).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
    [Fact]
    public void EquipmentUsesEffectiveIntegrityAndRequiresInteractionWhenInBackpack()
    {
        var s = WithWeapon(Setup()); var item = s.Assets!.Items!.Single() with { Integrity = 0, Destroyed = false, Overlays = [new("temporary", PropertyBinding.Integrity, WrittenValue: 40)] };
        s = s with { Assets = s.Assets with { Items = [item] } };
        Assert.True(CombatValidation.Equipment(s, B, "piece", ItemKind.Weapon).IsSuccess);
        s = s with { Assets = s.Assets with { Items = [item with { Position = "mochila" }] } };
        Assert.False(CombatValidation.Equipment(s, B, "piece", ItemKind.Weapon).IsSuccess);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.Interact, ActorId: B, ItemId: "piece", ItemPosition: "mão"));
        Assert.False(Encounter(s).Turn!.BonusAvailable); Assert.True(Encounter(s).Turn!.MainAvailable);
    }
    [Fact]
    public void ClockStopsAtDecisionAndContinuesToOriginalRoundTargetWithoutRepeatingTicks()
    {
        var s = Setup();
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.RegisterTimedEffect, Effect: new("decision", A, TimedEffectKind.Decision, 5, Dangerous: true, Source: "fixture"), Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(5, s.Timeline!.Seconds); Assert.NotNull(s.Timeline.Decision); Assert.Null(Encounter(s).Turn); Assert.True(Encounter(s).RoundDue);
        Assert.False(CombatEngine.Validate(s, new(CombatAction.ContinueRound)).IsSuccess);
        s = ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, EffectId: "decision", Approve: true, Reason: "Fixture")).Value!;
        Assert.NotNull(s);
        s = Do(s, new(CombatAction.ContinueRound)); Assert.Equal(10, s.Timeline!.Seconds); Assert.Equal(2, Encounter(s).Round);
        Assert.Single(Encounter(s).Events!, e => e.Kind == "round_started");
    }
    [Fact]
    public void FirstEchoIsNarrativeThenPermanentControlAtLeastEightyAndCrimsonTemporarilyNinetyFive()
    {
        var a = Sheet(); a = a with { Resources = a.Resources! with { ControlOverride = .5m, Policies = [new("own", "Teste", "test-1", EnergyCategory.Conventional, 19, EcoEligible: true, SurchargeApplies: false, Source: "fixture")] } };
        var s = Setup(a: a, b: Sheet(1000), pa: Profile(A, Attack(damage: 1) with { EchoEligible = true, EnergyPolicyIds = ["own"] }));
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, AuthorizeFirstEcho: true, PhysicalRolls: [new(20, 20)]));
        Assert.True(Character(s, A).Secrets.Access!.FirstEcho); Assert.Equal(.8m, EnergyRules.Derive(Character(s, A)).Value!.Control);
        Assert.Equal(981, Character(s, A).CurrentEnergy); Assert.Null(Encounter(s).Events!.Single(e => e.Kind == "attack").EchoDie);
        var paid = CombatValidation.Payment(Character(s, A), ["own"], true).Value!;
        Assert.Equal(961, paid.CurrentEnergy); Assert.Equal(.8m, EnergyRules.Derive(paid).Value!.Control);
    }
    [Fact]
    public void CombatHealingPreservesSolarRestrictionsAndDoesNotRebuildAnatomy()
    {
        var s = Setup(pa: Profile(A) with { Heals = [new("regen", "Regeneração de teste", "fixture", 10, Method: HealingMethod.Regeneration), new("cure", "Cura de teste", "fixture", 10)] });
        var damage = HealthRules.Damage(Character(s, B), new(HealthAction.Damage, 20, HealthParcelKind.Solar, "Fixture solar", HealingRestriction.NoRegeneration), "solar", 0).Value!;
        s = s with { Characters = s.Characters.Select(c => c.Id == B ? c with { Sheet = damage } : c).ToList() };
        var change = new CombatChange(CombatAction.Heal, ActorId: A, TargetId: B, HealId: "regen", ParcelIds: ["solar"]);
        Assert.Equal("healing_restricted", CombatEngine.Validate(s, change).Error); Assert.True(Encounter(s).Turn!.MainAvailable);
        s = Do(s, change with { HealId = "cure" }); Assert.Equal(60, Character(s, B).CurrentHp);
        Assert.Equal(10, Character(s, B).Resources!.Health!.Parcels!.Single().Remaining);
    }
    [Fact]
    public void OpportunityOnEntryUsesBoundaryAndGrappledMovementCannotBeForged()
    {
        var s = Setup(pa: Profile(A, x: 5), pb: Profile(B, Attack(damage: 1), x: 0) with { OpportunityOnEntry = true });
        s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(1)));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "hit", PhysicalRolls: [new(20, 20)]));
        Assert.Contains(Encounter(s).Events!, e => e.Kind == "opportunity_attack"); Assert.Equal(new Position3(1), Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("hold", "grappled", "fixture", B, Remaining: 3)));
        Assert.False(CombatEngine.Validate(s, new(CombatAction.Move, ActorId: A, Destination: new(2))).IsSuccess);
        // Escapar não pede aprovação de ninguém.
        Assert.True(CombatEngine.Validate(s, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Escape)).IsSuccess);
    }
}
