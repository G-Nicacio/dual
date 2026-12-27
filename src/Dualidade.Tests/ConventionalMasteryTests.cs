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
}
