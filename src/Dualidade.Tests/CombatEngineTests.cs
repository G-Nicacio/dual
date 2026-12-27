using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class CombatEngineTests
{
    public static readonly Guid A = Guid.Parse("00000000-0000-4000-8000-000000000011"), B = Guid.Parse("00000000-0000-4000-8000-000000000012");
    public static SheetState Sheet(decimal con = 10, int level = 1)
    {
        var s = SheetRules.Create() with { Level = level, Experience = SheetRules.ExperienceToReach(level), Secrets = new(EnergyStock: 100000), CurrentEnergy = 1000 };
        s = s with { Attributes = s.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? con : 10, NaturalBudgetCost = 0 }).ToArray() };
        s = s with { CurrentHp = SheetRules.HpMaximum(s) }; return s with { Resources = new(ControlOverride: 1, Policies: [], Health: HealthRules.Initialize(s)) };
    }
    public static CombatAttack Attack(string id = "hit", decimal damage = 40, decimal bonus = 0) => new(id, "Golpe sintético", "fixture", "test-1", AttributeKind.Strength, [],
        [new(DamageType.Physical, damage)], AccuracyBonus: bonus, KnownToController: true);
    public static CombatProfile Profile(Guid id, CombatAttack? attack = null, decimal defense = 0, decimal x = 0) => new(id, new(x), "fixture aprovada, não cânone", [attack ?? Attack()],
        DefenseBonus: defense, PendingAllocationApproval: "Ressalva de fixture para catálogo P01 incompleto", ManualGeometryApproved: true, StanceNormalTurns: 1);
    public static CampaignState Setup(SheetState? a = null, SheetState? b = null, CombatProfile? pa = null, CombatProfile? pb = null, string seed = "fixture-seed")
    {
        var s = new CampaignState(Guid.NewGuid(), "Duelo sintético", 0, [], [new(A, "A", "", "", "", true, null, Sheet: a ?? Sheet()), new(B, "B", "", "", "", true, null, Sheet: b ?? Sheet())], [], [], [], [], [], [], [], Timeline: new());
        var r = CombatEngine.Apply(s, Guid.Parse("00000000-0000-4000-8000-000000000013"), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [pa ?? Profile(A), pb ?? Profile(B, x: 1)]), seed);
        Assert.True(r.IsSuccess, r.Error); return Do(r.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    public static Encounter Encounter(CampaignState s) => s.Encounters!.Single();
    public static SheetState Character(CampaignState s, Guid id) => s.Characters.Single(c => c.Id == id).Sheet!;
    public static CampaignState Do(CampaignState s, CombatChange c)
    {
        var r = CombatEngine.Apply(s, Guid.NewGuid(), c with { Reason = c.Reason ?? "Fixture" }); Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }
    [Theory]
    [InlineData(DefenseChoice.None, 0)]
    [InlineData(DefenseChoice.Block, 17)]
    public void C001_ChosenBlockResolvesEvenWhenPassiveWouldHaveMissed(DefenseChoice defense, decimal expected)
    {
        var s = Setup(b: Sheet(16), pa: Profile(A, Attack(bonus: 14)), pb: Profile(B, defense: 14, x: 1));
        var hp = Character(s, B).CurrentHp; var cursor = Encounter(s).RandomCursor;
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        Assert.NotNull(Encounter(s).Pending); Assert.Equal(cursor, Encounter(s).RandomCursor); Assert.True(Encounter(s).Turn!.MainAvailable);
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: defense, PhysicalRolls: [new(20, 10)]));
        Assert.Equal(hp - expected, Character(s, B).CurrentHp); Assert.Equal(defense == DefenseChoice.None ? 0 : 1, Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.False(Encounter(s).Turn!.MainAvailable);
    }
    [Fact]
    public void C007_C012_ParryCounterAttackDoesNotOpenAnotherReaction()
    {
        var s = Setup(pb: Profile(B, Attack(damage: 1), x: 1) with { CounterAttackId = "hit" });
        s = Do(s, new(CombatAction.AddCondition, TargetId: B, Condition: new("stance", "stance", "fixture", Remaining: 2)));
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Parry, PhysicalRolls: [new(20, 2), new(20, 20)]));
        Assert.Null(Encounter(s).Pending); Assert.Single(Encounter(s).Events!, e => e.Kind == "counter_attack");
        Assert.Equal(0, Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).ReactionsUsed);
    }
    [Fact]
    public void StanceWithoutADurationInTheProfileLastsUntilTheEndOfTheNextTurn()
    {
        static bool Standing(CampaignState s) => (Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Conditions ?? []).Any(c => c.DefinitionId == "stance");
        var s = Do(Setup(pa: Profile(A) with { StanceNormalTurns = null }), new(CombatAction.Stance, ActorId: A)); Assert.True(Standing(s));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.True(Standing(s)); s = Do(s, new(CombatAction.EndTurn, ActorId: B)); Assert.True(Standing(s));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.False(Standing(s));
    }
    [Fact]
    public void C005_EchoPaysOnceRefundsOnlyControlDifferenceAndKeepsSecretDieInPrivateEvent()
    {
        var a = Sheet(level: 4); a = a with
        {
            Secrets = a.Secrets with { Access = new(FirstEcho: true) },
            Resources = a.Resources! with
            {
                ControlOverride = .5m,
                Policies = [new("own", "Fixture", "test-1", EnergyCategory.Conventional, 25, true, SurchargeApplies: false, EcoEligible: true, Source: "fixture")]
            }
        };
        var s = Setup(a, Sheet(1000), Profile(A, Attack(damage: 1000) with { EchoEligible = true, EnergyPolicyIds = ["own"] }));
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 20), new(4, 4)]));
        var attack = Encounter(s).Events!.Single(e => e.Kind == "attack"); Assert.True(attack.Echo); Assert.Equal(4, attack.EchoDie); Assert.Equal(2000, attack.Damage!.Final);
        Assert.Equal(975, Character(s, A).CurrentEnergy); Assert.Empty(Character(s, A).Resources!.ManifestationOverloads ?? []);
        Assert.Equal(3, Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).CrimsonRounds); Assert.Single(Encounter(s).Recoveries!);
    }
    [Fact]
    public void InvalidAttackDoesNotChangeResourcesOrRandomCursorAndPreviewIsPure()
    {
        var s = Setup(pb: Profile(B, x: 50)); var frozen = JsonSerializer.Serialize(s);
        var c = new CombatChange(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit");
        Assert.Equal("combat_target_out_of_range", CombatEngine.Validate(s, c).Error); Assert.False(CombatEngine.Apply(s, Guid.NewGuid(), c).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
    [Fact]
    public void GlobalRoundAndExtraTurnAreSeparateAndReactionRefreshOnlyHappensAtRound()
    {
        var s = Setup(); s = Do(s, new(CombatAction.ExtraTurn, TargetId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.True(Encounter(s).Turn!.Extra); Assert.Equal(0, s.Timeline!.Seconds);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(B, Encounter(s).Turn!.CharacterId); Assert.Equal(0, s.Timeline!.Seconds);
        s = Do(s, new(CombatAction.EndTurn, ActorId: B)); Assert.Equal(10, s.Timeline!.Seconds); Assert.Equal(2, Encounter(s).Round);
    }
    [Fact]
    public void OpportunityCanCancelMovementWithoutUndoingDamage()
    {
        var attack = Attack(damage: 1) with { OnHitConditions = [new("immobilized", "immobilized", "fixture", Remaining: 2, Restrictions: ActionRestriction.Movement)] };
        var s = Setup(pb: Profile(B, attack, x: 1)); var hp = Character(s, A).CurrentHp;
        s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(5)));
        Assert.Equal("movement", Encounter(s).Pending!.Kind);
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "hit", PhysicalRolls: [new(20, 20)]));
        Assert.Equal(new Position3(0), Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
        Assert.True(Character(s, A).CurrentHp < hp); Assert.Contains(Encounter(s).Events!, e => e.Kind == "movement_cancelled");
    }
    [Fact]
    public void C011_NaturalTwentyAtZeroReturnsExactlyOneHpAndDoesNotInventLedgerOrder()
    {
        var s = SurvivalRulesTests.Survivors(Setup()); var damage = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.Damage, 1000, Origin: "fixture"), Reason: "Fixture")); Assert.True(damage.IsSuccess);
        s = Do(damage.Value!, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.Equal(1, Character(s, A).CurrentHp); Assert.Equal(LifeState.Alive, Character(s, A).Resources!.Health!.Life);
        Assert.True(Character(s, A).Resources!.Health!.RequiresArbitration); Assert.Contains(Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Conditions!, c => c.DefinitionId == "prone");
    }
}
