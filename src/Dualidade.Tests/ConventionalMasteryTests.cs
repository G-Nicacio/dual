using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class ConventionalMasteryTests
{
    private const string V = "test-1";
    private static SheetState Trained(string family, int rank, int strength = 1000) => Sheet() with
    {
        Attributes = [.. Sheet().Attributes.Select(a => a.Kind == AttributeKind.Strength ? a with { NaturalValue = strength } : a)],
        Masteries = [new(family, rank, 0)]
    };
    // O dono da arma é sempre "owner"; a outra pessoa usa o golpe sintético de dano fixo.
    private static CampaignState Duel(string family, int rank, Guid? owner = null, decimal distance = 1, decimal reach = 2, ItemKind kind = ItemKind.Weapon,
        AnatomyRegion[]? anatomy = null, bool opponentUnarmed = false)
    {
        var who = owner ?? A;
        var weapon = new ItemModel("weapon", V, "Arma sintética", kind, "fixture", true, WeightKg: 1, MaximumIntegrity: 1000,
            Weapon: kind == ItemKind.Weapon ? new(family, [new(1, 10)], [AttributeKind.Strength], reach, 1) : null,
            Defense: kind == ItemKind.Shield ? new("shield", 0, 0, 0, 0) : null);
        var items = new[] { new ItemInstance("piece", weapon.Id, V, "Peça", who, "mão", null, 1000, WeightKg: 1, Ammunition: 9) };
        var state = new CampaignState(Guid.NewGuid(), "Duelo sintético", 0, [],
            [new(A, "A", "", "", "", true, null, Sheet: who == A ? Trained(family, rank) : Sheet()), new(B, "B", "", "", "", true, null, Sheet: who == B ? Trained(family, rank) : Sheet())],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new(Catalog: new(Items: [weapon]), Items: items));
        CombatProfile Make(Guid id, decimal x)
        {
            var profile = Profile(id, x: x) with { Anatomy = anatomy };
            if (id != who) return profile;
            return kind == ItemKind.Shield ? profile with { ShieldId = "piece" }
                : profile with { Attacks = [new("swing", "Golpe", "fixture", V, AttributeKind.Strength, [], WeaponId: "piece")] };
        }
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [Make(A, 0), Make(B, distance)]), "seed");
        Assert.True(created.IsSuccess, created.Error);
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    private static Participant P(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id);
    private static CampaignState Swing(CampaignState s, int natural = 15, int die = 5, string? region = null, int rank = 3, DefenseChoice defense = DefenseChoice.None)
    {
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", RegionId: region));
        return Do(s, new(CombatAction.React, ActorId: B, Defense: defense, PhysicalRolls: [new(20, natural), .. Enumerable.Repeat(new DiceRoll(10, die), 1 + Math.Min(rank, 3))]));
    }
    private static CombatEvent Last(CampaignState s, string kind = "attack") => Encounter(s).Events!.Last(e => e.Kind == kind);
    private static CampaignState Pass(CampaignState s, Guid actor) => Do(s, new(CombatAction.EndTurn, ActorId: actor));

    [Theory]
    [InlineData(3, 1.6, 0)]
    [InlineData(4, 1.6, 3)]
    [InlineData(4, 1.5, 0)]
    public void FlexibleExpertIsMoreAccurateOnlyOutsideCloseRange(int rank, double distance, decimal bonus)
    {
        var s = Swing(Duel("flexible", rank, distance: (decimal)distance, reach: 5), natural: 10);
        var plain = Swing(Duel("long-blades", rank, distance: (decimal)distance, reach: 5), natural: 10);
        Assert.Equal(bonus, Last(s).AttackTotal - Last(plain).AttackTotal);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void FlexibleMasterCannotBeParriedButCanBeBlocked(int rank, bool parry)
    {
        var s = Duel("flexible", rank);
        Assert.Equal(parry, P(s, A).Profile.Attacks.Single().ParryCompatible);
        Assert.True(P(s, A).Profile.Attacks.Single().Blockable);
    }

    [Theory]
    [InlineData(3, false, false)]
    [InlineData(4, true, false)]
    [InlineData(5, true, true)]
    public void ShieldBenefitsComeFromTheMasteryAndNeedAShield(int rank, bool expert, bool half)
    {
        var profile = P(Duel("shields", rank, B, kind: ItemKind.Shield), B).Profile;
        Assert.Equal((expert, half), (profile.ShieldExpert, profile.ShieldMasterHalfBlock));
        var bare = ConventionalMasteryRules.Bind(Trained("shields", 5), Profile(B));
        Assert.False(bare.ShieldExpert || bare.ShieldMasterHalfBlock);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void BowExpertWidensTheCriticalOnlyAfterAStillTurn(int rank, bool wide)
    {
        var s = Duel("bows", rank, reach: 20);
        Assert.False(Last(Swing(s, natural: 19, rank: rank)).Critical); // Ainda não houve turno anterior.
        Assert.Null(P(s, A).LastTurnMovement);
        var still = Pass(Pass(s, A), B);
        Assert.Equal(wide ? 0 : null, P(still, A).LastTurnMovement);
        Assert.Equal(wide, Last(Swing(still, natural: 19, rank: rank)).Critical);
        Assert.False(Last(Swing(still, natural: 18, rank: rank)).Critical);
        var walked = Pass(Pass(Do(s, new(CombatAction.Move, ActorId: A, Destination: new(-1))), A), B);
        Assert.False(Last(Swing(walked, natural: 19, rank: rank)).Critical);
    }

    [Theory]
    [InlineData(4, -5)]
    [InlineData(5, -2.5)]
    public void BowMasterHalvesTheAimedPenaltyOnlyUnderTheExpertCondition(int rank, decimal penalty)
    {
        AnatomyRegion[] body = [new("head", "Cabeça"), new("torso", "Tronco")];
        var s = Duel("bows", rank, reach: 20, anatomy: body);
        Assert.Equal(-5, Last(Swing(s, region: "head")).AttackTotal - Last(Swing(s)).AttackTotal);
        s = Pass(Pass(s, A), B);
        Assert.Equal(penalty, Last(Swing(s, region: "head")).AttackTotal - Last(Swing(s)).AttackTotal);
    }

    [Theory]
    [InlineData(4, 6, true)]
    [InlineData(4, 5, false)]
    [InlineData(3, 10, false)]
    public void BluntExpertSlowsOnlyAboveTheAverage(int rank, int die, bool slowed)
    {
        var s = Duel("blunt", rank); var full = CombatMovement.Maximum(s, Encounter(s), B);
        // Quatro dados: média 22. Com 6 em cada, 24; com 5 em cada, 20.
        s = Swing(s, die: die, rank: rank);
        Assert.Equal(slowed, (P(s, B).Conditions ?? []).Any(c => c.DefinitionId == ConventionalMasteryRules.SlowedByImpact));
        Assert.Equal(slowed ? full / 2 : full, CombatMovement.Maximum(s, Encounter(s), B));
        if (!slowed) return;
        s = Pass(Pass(s, A), B);
        Assert.Equal(full, CombatMovement.Maximum(s, Encounter(s), B));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 3)]
    public void PolearmExpertAndCrossbowExpertMeetInTheOpportunityAttack(int rank, decimal bonus)
    {
        CombatEvent Leave(CampaignState s, string attack, int dice)
        {
            s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(-5)));
            s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: attack, PhysicalRolls: [new(20, 15), .. Enumerable.Repeat(new DiceRoll(10, 1), dice)]));
            return Last(s, "opportunity_attack");
        }
        Assert.Equal(bonus, Leave(Duel("polearms", rank, B), "swing", 4).AttackTotal - Leave(Duel("long-blades", rank, B), "swing", 4).AttackTotal);
        var archer = Duel("crossbows", rank);
        decimal Defense(bool opportunity) => CombatAttackResolution.Defenses(new(archer, Encounter(archer), Guid.Empty, null), A, opportunity: opportunity).Passive;
        Assert.Equal(bonus, Defense(true) - Defense(false));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void PolearmMasterAlsoReactsToWhoComesIn(int rank, bool reacts)
    {
        var s = Do(Duel("polearms", rank, B, distance: 6), new(CombatAction.Move, ActorId: A, Destination: new(5)));
        Assert.Equal(reacts, Encounter(s).Pending is not null);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void MartialArtsMasterAnswersASuccessfulDodge(int rank, bool answers)
    {
        var s = Duel("martial-arts", rank, B);
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var rolls = answers ? new DiceRoll[] { new(20, 2), new(20, 15), new(10, 1), new(10, 1), new(10, 1), new(10, 1) } : [new(20, 2)];
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Dodge, PhysicalRolls: rolls));
        Assert.Equal(answers, Encounter(s).Events!.Any(e => e.Kind == "counter_attack"));
        Assert.Equal(1, P(s, B).ReactionsUsed);
    }

    [Fact]
    public void MartialArtsExpertHelpsManeuversExceptEscaping()
    {
        foreach (var maneuver in Enum.GetValues<ManeuverKind>())
        {
            Assert.Equal(maneuver == ManeuverKind.Escape ? 0 : 3, ConventionalMasteryRules.Maneuver(Trained("martial-arts", 4), maneuver));
            Assert.Equal(0, ConventionalMasteryRules.Maneuver(Trained("martial-arts", 3), maneuver));
        }
    }

    private static ConditionInstance Back(Guid? to = null) => new("back", ConventionalMasteryRules.BackTurned, "Mestre: de costas", to, Remaining: 9);
    [Theory]
    [InlineData(3, false, 0, false)]
    [InlineData(4, false, 3, false)]
    [InlineData(5, false, 3, true)]
    [InlineData(5, true, 0, false)]
    public void ShortBladesPunishATurnedBack(int rank, bool towardsSomeoneElse, int bonus, bool critical)
    {
        var plain = Swing(Duel("short-blades", rank), natural: 18);
        var turned = Do(Duel("short-blades", rank), new(CombatAction.AddCondition, Reason: "Fixture", TargetId: B, Condition: Back(towardsSomeoneElse ? B : A)));
        turned = Swing(turned, natural: 18);
        Assert.Equal(bonus, Last(turned).AttackTotal - Last(plain).AttackTotal);
        Assert.Equal(critical, Last(turned).Critical);
    }

    [Fact]
    public void LongBladesRerollKeepsTheBestAndSpendsOnlyBelowAverage()
    {
        CampaignState Cut(CampaignState s, params int[] dice)
        {
            s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", RerollDamage: true));
            return Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15), .. dice.Select(d => new DiceRoll(10, d))]));
        }
        RestUseCounter? Uses(CampaignState s) => s.Characters.Single(c => c.Id == A).Sheet!.Resources!.Counters?.SingleOrDefault(c => c.Id == ConventionalMasteryRules.RerollCounter);
        var good = Cut(Duel("long-blades", 4), 6, 6, 6, 6);
        Assert.Null(Uses(good));
        var better = Cut(Duel("long-blades", 4), 1, 1, 1, 1, 5, 5, 5, 5);
        Assert.Equal((1, 2, RechargeKind.Short), (Uses(better)!.Value, Uses(better)!.Maximum, Uses(better)!.Recharge));
        Assert.Equal(200, Last(better).Damage!.Gross);
        var worse = Cut(Duel("long-blades", 4), 2, 2, 2, 2, 1, 1, 1, 1);
        Assert.Equal(80, Last(worse).Damage!.Gross);
        var untrained = Duel("long-blades", 3);
        Assert.Equal("mastery_use_unavailable", CombatEngine.Validate(untrained, new(CombatAction.Attack, EncounterId: Encounter(untrained).Id, ActorId: A, TargetId: B, AttackId: "swing", RerollDamage: true)).Error);
    }

    [Fact]
    public void BluntMasterOpensOneFreeShoveAfterTheActionIsGone()
    {
        CampaignState Approved(CampaignState s) => s with
        {
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A
            ? p with { Profile = p.Profile with { ManeuverApprovals = [new(ManeuverKind.Trip, B, "Fixture"), new(ManeuverKind.Grapple, B, "Fixture")] } } : p).ToArray() }]
        };
        CombatChange Try(CampaignState s, ManeuverKind kind) => new(CombatAction.Maneuver, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, Maneuver: kind);
        var expert = Swing(Approved(Duel("blunt", 4)), die: 1);
        Assert.Equal("combat_action_unavailable", CombatEngine.Validate(expert, Try(expert, ManeuverKind.Trip)).Error);
        var master = Swing(Approved(Duel("blunt", 5)), die: 1);
        Assert.Equal("combat_action_unavailable", CombatEngine.Validate(master, Try(master, ManeuverKind.Grapple)).Error);
        master = Do(master, Try(master, ManeuverKind.Trip));
        master = Do(master, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 20), new(20, 1)]));
        Assert.Contains(P(master, B).Conditions!, c => c.DefinitionId == "prone");
        Assert.Equal("combat_action_unavailable", CombatEngine.Validate(master, Try(master, ManeuverKind.Trip)).Error);
    }

    [Theory]
    [InlineData(4, true, false)]
    [InlineData(5, false, false)]
    [InlineData(5, true, true)]
    public void CrossbowMasterTradesTheReactionForAShotAfterMoving(int rank, bool move, bool allowed)
    {
        var s = Swing(Duel("crossbows", rank, distance: 5, reach: 40), die: 1);
        if (move) s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(1)));
        var again = new CombatChange(CombatAction.Attack, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, AttackId: "swing");
        Assert.Equal(allowed ? null : "combat_action_unavailable", CombatEngine.Validate(s, again).Error);
        if (!allowed) return;
        s = Swing(s, die: 1);
        Assert.Equal(1, P(s, A).ReactionsUsed);
        Assert.False(CombatEngine.Validate(s, again).IsSuccess);
    }

    private static readonly Guid C = Guid.Parse("00000000-0000-4000-8000-0000000000c1");
    // B ataca A; quem responde é C, do mesmo grupo de A, ou o próprio A.
    private static CampaignState Trio(string family, int rank, decimal guardX = 4, decimal reach = 40, bool sameTeam = true)
    {
        var weapon = new ItemModel("weapon", V, "Arma sintética", ItemKind.Weapon, "fixture", true, WeightKg: 1, MaximumIntegrity: 1000, Weapon: new(family, [new(1, 10)], [AttributeKind.Strength], reach, 1));
        var state = new CampaignState(Guid.NewGuid(), "Trio sintético", 0, [],
            [new(A, "A", "", "", "", true, null, Sheet: Sheet()), new(B, "B", "", "", "", true, null, Sheet: Sheet()), new(C, "C", "", "", "", true, null, Sheet: Trained(family, rank))],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new(Catalog: new(Items: [weapon]), Items: [new("piece", weapon.Id, V, "Peça", C, "mão", null, 1000, WeightKg: 1, Ammunition: 9)]));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Trio", Reason: "Fixture", Profiles: [
            Profile(A, x: 1) with { Team = "um" }, Profile(B, x: 0) with { Team = "dois" },
            Profile(C, x: guardX) with { Team = sameTeam ? "um" : "tres", Attacks = [new("swing", "Golpe", "fixture", V, AttributeKind.Strength, [], WeaponId: "piece")] }]), "seed");
        Assert.True(created.IsSuccess, created.Error);
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 5), new(20, 20), new(20, 1)]));
    }
    private static CampaignState Strike(CampaignState s) => Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: P(s, B).Profile.Attacks[0].Id));

    [Fact]
    public void LongBladesMasterStepsInAndBecomesTheTarget()
    {
        var s = Strike(Trio("long-blades", 5));
        // A pessoa atacada responde primeiro pela iniciativa; a escolha dela fica guardada.
        while (Encounter(s).Pending!.ReactorId != C) s = Do(s, new(CombatAction.React, ActorId: Encounter(s).Pending!.ReactorId));
        var step = new CombatChange(CombatAction.InterceptAttack, EncounterId: Encounter(s).Id, ActorId: C, Destination: new(1.5m));
        Assert.Equal("insufficient_movement", CombatEngine.Validate(s, step with { Destination = new(3.5m) }).Error);
        var hp = s.Characters.Single(c => c.Id == A).Sheet!.CurrentHp;
        s = Do(s, step with { PhysicalRolls = [new(20, 15)] });
        Assert.Null(Encounter(s).Pending);
        Assert.Equal(C, Last(s).TargetId);
        Assert.Equal((1, 1.5m), (P(s, C).ReactionsUsed, P(s, C).Profile.Position.X));
        Assert.Equal(hp, s.Characters.Single(c => c.Id == A).Sheet!.CurrentHp);
    }

    [Theory]
    [InlineData("long-blades", 4, true)]
    [InlineData("long-blades", 5, false)]
    [InlineData("firearms", 4, true)]
    public void NobodyElseIsAskedWithoutTheMastery(string family, int rank, bool sameTeam)
    {
        var s = Strike(Trio(family, rank, sameTeam: sameTeam));
        Assert.Null(Encounter(s).Pending!.Priority);
        Assert.False(CombatEngine.Validate(s, new(CombatAction.InterceptAttack, EncounterId: Encounter(s).Id, ActorId: C, Destination: new(1.5m))).IsSuccess);
        Assert.False(CombatEngine.Validate(s, new(CombatAction.InterruptShot, EncounterId: Encounter(s).Id, ActorId: C, AttackId: "swing")).IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirearmMasterOnlyStopsWhoeverCannotActAnymore(bool lethal)
    {
        var s = Trio("firearms", 5);
        if (lethal) s = s with { Characters = [.. s.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { CurrentHp = 1 } } : c)] };
        s = Strike(s);
        while (Encounter(s).Pending!.ReactorId != C) s = Do(s, new(CombatAction.React, ActorId: Encounter(s).Pending!.ReactorId));
        s = Do(s, new(CombatAction.InterruptShot, ActorId: C, AttackId: "swing", PhysicalRolls: [new(20, 15), .. Enumerable.Repeat(new DiceRoll(10, 1), 4)]));
        s = ReactionPriorityRules.Reconcile(s, Guid.NewGuid()).Value!;
        Assert.Equal(B, Last(s, "interrupt_shot").TargetId);
        Assert.Equal((1, 8), (P(s, C).ReactionsUsed, s.Assets!.Items!.Single().Ammunition));
        Assert.Equal(lethal, Encounter(s).Events!.Any(e => e.Kind == "attack_interrupted"));
        Assert.Equal(!lethal, Encounter(s).Events!.Any(e => e.Kind == "attack"));
        Assert.Null(Encounter(s).Pending);
        Assert.False(Encounter(s).Turn!.MainAvailable);
    }

    [Theory]
    [InlineData("firearms", 3, CombatCost.Bonus, false, true)]
    [InlineData("firearms", 4, CombatCost.Bonus, true, true)]
    [InlineData("crossbows", 5, CombatCost.Main, true, false)]
    public void ReloadCostsWhatTheModelSaysAndIsFreeForFirearmExperts(string family, int rank, CombatCost cost, bool bonusLeft, bool mainLeft)
    {
        var s = Duel(family, rank, reach: 40);
        var catalog = s.Assets!.Catalog!; var gun = catalog.Items![0] with { Mechanics = new(AmmunitionType: "carga", Magazine: 4, ReloadCost: cost) };
        var ammo = new ItemModel("ammo", V, "Carga sintética", ItemKind.Ammunition, "fixture", true, WeightKg: 0, Mechanics: new(AmmunitionType: "carga"));
        var other = ammo with { Id = "other", Mechanics = new(AmmunitionType: "outra") };
        s = s with
        {
            Assets = s.Assets with
            {
                Catalog = catalog with { Items = [gun, ammo, other] },
                Items = [s.Assets.Items![0] with { Ammunition = 1 }, new("stack", "ammo", V, "Pilha", A, "cinto", null, 100, Quantity: 2, WeightKg: 0), new("wrong", "other", V, "Pilha", A, "cinto", null, 100, Quantity: 9, WeightKg: 0)]
            }
        };
        var reload = new CombatChange(CombatAction.Reload, EncounterId: Encounter(s).Id, ActorId: A, ItemId: "piece", AmmunitionId: "stack");
        Assert.Equal("combat_ammunition_unavailable", CombatEngine.Validate(s, reload with { AmmunitionId = "wrong" }).Error);
        s = Do(s, reload);
        Assert.Equal((3, 0), (s.Assets!.Items!.Single(i => i.Id == "piece").Ammunition, s.Assets.Items!.Single(i => i.Id == "stack").Quantity));
        Assert.Equal((bonusLeft, mainLeft), (Encounter(s).Turn!.BonusAvailable, Encounter(s).Turn!.MainAvailable));
        Assert.False(CombatEngine.Validate(s, reload).IsSuccess);
    }
}
