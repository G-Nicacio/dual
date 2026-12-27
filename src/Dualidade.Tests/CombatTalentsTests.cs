using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.ArenaExecutionTests;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class CombatTalentsTests
{
    private const string V = "test-1";
    internal static TalentDefinition Talent(TalentEffectKind kind, decimal? value = null, int? uses = null) => Talent("fx-" + kind, uses, new TalentEffect(kind, "Fixture", value));
    private static TalentDefinition Talent(string id, int? uses, params TalentEffect[] effects) => new(id, "Talento " + id, "Fixture", 1, 1, [], "Fixture", "fixture", V, true, true, uses, effects, uses is null ? RechargeKind.None : RechargeKind.Short);
    private static readonly TalentDefinition Heavy = Talent("heavy", null, new(TalentEffectKind.HeavyPenalty, "Fixture", 3), new(TalentEffectKind.HeavyDamage, "Fixture", .25m));
    private static readonly TalentDefinition Committed = Talent("committed", null, new(TalentEffectKind.CommittedPenalty, "Fixture", 5), new(TalentEffectKind.CommittedDamage, "Fixture", .5m));

    internal static CampaignState Learn(CampaignState s, Guid who, params TalentDefinition[] talents)
    {
        s = s with { TalentCatalog = [.. s.TalentCatalog ?? [], .. talents.Where(t => (s.TalentCatalog ?? []).All(o => o.Id != t.Id))], TalentRevisionHistory = [], TalentExecutorAuthorizations = s.TalentExecutorAuthorizations ?? [] };
        foreach (var t in talents) s = TalentExecutorRules.SetAuthorization(s, new(t.Id, t.Version), A, "fixture", true).Value!;
        return s with { Characters = s.Characters.Select(c => c.Id == who ? c with { Sheet = c.Sheet! with { Talents = talents.Select(t => new TalentAcquisition(t.Id, t.Version, t.Cost, null, t.MaxUses, t.MaxUses, t.RestRecharge)).ToArray() } } : c).ToList() };
    }
    private static CombatAttack Blade(Guid owner, bool counter = false) => new(counter ? "counter" : "swing", "Golpe", "fixture", V, AttributeKind.Strength, [], WeaponId: "blade-" + (owner == A ? "a" : "b"), ParryCompatible: true);
    private static readonly CombatAttack Punch = new("punch", "Soco", "fixture", V, AttributeKind.Strength, [new(1, 10)], MasteryId: "martial-arts");
    private static CampaignState Scene(decimal distance = 1, int hands = 1, int reach = 1000, CombatAttack[]? own = null, bool shield = false, bool second = false)
    {
        var blade = new ItemModel("blade", V, "Lâmina", ItemKind.Weapon, "fixture", true, WeightKg: 1, MaximumIntegrity: 1000, Weapon: new("long-blades", [new(1, 10)], [AttributeKind.Strength], reach, hands), Mechanics: new());
        var guard = new ItemModel("guard", V, "Escudo", ItemKind.Shield, "fixture", true, WeightKg: 1, MaximumIntegrity: 1000, Defense: new("shield", 0, 4, 0, 0));
        ItemInstance Piece(string id, string model, Guid owner) => new(id, model, V, id, owner, "mão", null, 1000, WeightKg: 1);
        var state = new CampaignState(Guid.NewGuid(), "Duelo sintético", 0, [], [new(A, "A", "", "", "", true, null, Sheet: Sheet()), new(B, "B", "", "", "", true, null, Sheet: Sheet())], [], [], [], [], [], [], [], Timeline: new(),
            Assets: new(Catalog: new(Items: [blade, guard]), Items: [Piece("blade-a", "blade", A), Piece("blade-b", "blade", B), Piece("blade-c", "blade", A), Piece("guard-b", "guard", B)]));
        var pa = Profile(A) with { Attacks = [.. own ?? [Blade(A)], .. second ? new[] { Blade(A) with { Id = "off", WeaponId = "blade-c" } } : []], ReactionCapacity = 9 };
        var pb = Profile(B, x: distance) with { Attacks = [Blade(B), Blade(B, true)], CounterAttackId = "counter", ShieldId = shield ? "guard-b" : null, ReactionCapacity = 9 };
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [pa, pb]), "seed"); Assert.True(created.IsSuccess, created.Error);
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    private static CampaignState With(CampaignState s, Guid id, Func<Participant, Participant> change) => s with { Encounters = [Encounter(s) with { Participants = [.. Encounter(s).Participants.Select(p => p.Profile.CharacterId == id ? change(p) : p)] }] };
    private static CampaignState Feel(CampaignState s, Guid id, params string[] conditions) => With(s, id, p => p with { Conditions = [.. conditions.Select(c => new ConditionInstance(c, c, "fixture", Remaining: 9))] });
    private static CampaignState Tired(CampaignState s, Guid id) => With(s, id, p => p with { ReactionsUsed = 9 });
    private static CampaignState Fresh(CampaignState s) { var e = Encounter(s); return s with { Encounters = [e with { Turn = e.Turn! with { MainAvailable = true, BonusAvailable = true } }] }; }
    private static CampaignState Round(CampaignState s) => Do(Do(s, new(CombatAction.EndTurn, ActorId: A)), new(CombatAction.EndTurn, ActorId: B));

    // O total sem o dado e a quantidade de dados de dano: tudo que um talento muda no golpe aparece aqui.
    private sealed record Outcome(CampaignState State, decimal Bonus, int Dice, bool Critical, decimal Gross, decimal Final);
    private static Outcome Strike(CampaignState s, int natural = 15, DefenseChoice defense = DefenseChoice.None, string attack = "swing", HeavyStrike heavy = HeavyStrike.None, Guid? by = null, int counter = 0, FollowStrike follow = FollowStrike.None, Guid? to = null)
    {
        string? why = null; var actor = by ?? A; var target = to ?? (actor == A ? B : A); s = Fresh(s); var planned = new CombatChange(CombatAction.Attack, EncounterId: Encounter(s).Id, ActorId: actor, TargetId: target, AttackId: attack, Heavy: heavy, Follow: follow, Reason: "Fixture");
        for (var dice = 0; dice <= 8; dice++)
        {
            DiceRoll[] rolls = counter > 0 ? [new(20, natural), new(20, counter), .. Enumerable.Repeat(new DiceRoll(10, 5), dice)] : [new(20, natural), .. Enumerable.Repeat(new DiceRoll(10, 5), dice)];
            Result<CampaignState> done;
            if (CombatEngine.Apply(s, Guid.NewGuid(), planned with { PhysicalRolls = rolls }) is { IsSuccess: true } direct && Encounter(direct.Value!).Pending is null) done = direct;
            else
            {
                var pending = CombatEngine.Apply(s, Guid.NewGuid(), planned); Assert.True(pending.IsSuccess, pending.Error); if (Encounter(pending.Value!).Pending is null) continue;
                done = CombatEngine.Apply(pending.Value!, Guid.NewGuid(), new(CombatAction.React, EncounterId: Encounter(s).Id, ActorId: target, Defense: defense, PhysicalRolls: rolls, Reason: "Fixture"));
            }
            if (!done.IsSuccess) { why = done.Error; continue; }
            var last = Encounter(done.Value!).Events!.Last(e => e.Kind == (counter > 0 ? "counter_attack" : "attack"));
            return new(done.Value!, last.AttackTotal!.Value - last.Natural!.Value, dice, last.Critical == true, last.Damage?.Gross ?? 0, last.Damage?.Final ?? 0);
        }
        throw new InvalidOperationException("nenhuma quantidade de dados resolveu o golpe: " + why);
    }

    [Fact]
    public void MissingOpensTheNextStrikeAgainstTheSameTargetUntilTheEndOfTheNextTurn()
    {
        var s = Learn(Scene(), A, Talent(TalentEffectKind.MissOpening, 2), Talent(TalentEffectKind.MissOpeningDie, 1)); var plain = Strike(s);
        var missed = Strike(s, 2).State; var read = Strike(missed); Assert.Equal((plain.Bonus + 2, plain.Dice + 1), (read.Bonus, read.Dice)); Assert.Equal(plain.Bonus, Strike(read.State).Bonus);
        var next = Round(missed); Assert.Equal(plain.Bonus + 2, Strike(next).Bonus); Assert.Equal(plain.Bonus, Strike(Round(next)).Bonus);
        // Duas armas na mão não são combate com uma única arma.
        Assert.Equal(plain.Bonus, Strike(Strike(Learn(Scene(second: true), A, Talent(TalentEffectKind.MissOpening, 2)), 2).State).Bonus);
    }

    [Fact]
    public void PersistentReadingLastsUntilItHits()
    {
        var s = Learn(Scene(), A, Talent(TalentEffectKind.MissOpening, 2), Talent(TalentEffectKind.MissOpeningPersists)); var plain = Strike(s).Bonus;
        var late = Round(Round(Round(Strike(s, 2).State))); var again = Strike(late, 2); Assert.Equal(plain + 2, again.Bonus); var hit = Strike(again.State); Assert.Equal(plain + 2, hit.Bonus); Assert.Equal(plain, Strike(hit.State).Bonus);
    }

    [Fact]
    public void ExposedTargetsAreEasierToCritAndLoseTheirRhythm()
    {
        var s = Learn(Scene(), A, Talent(TalentEffectKind.ExposedCritical, 1), Talent(TalentEffectKind.ExposedCriticalDie, 1), Talent(TalentEffectKind.RhythmBreak, 2)); var ready = Strike(s, 19); var exposed = Strike(Tired(s, B), 19);
        Assert.False(ready.Critical); Assert.True(exposed.Critical); Assert.Equal(ready.Dice + 1, exposed.Dice); Assert.Equal(ready.Dice, Strike(Tired(s, B)).Dice);
        // Reagir gasta a última reação, mas quem reagiu não estava exposto.
        Assert.False(Strike(With(s, B, p => p with { ReactionsUsed = 8 }), 19, DefenseChoice.Dodge).Critical);
        CampaignState Turn(CampaignState x) => Do(x, new(CombatAction.EndTurn, ActorId: A));
        var normal = Strike(Turn(ready.State), by: B); var broken = Strike(Turn(exposed.State), by: B); Assert.Equal(normal.Bonus - 2, broken.Bonus); Assert.Equal(normal.Bonus, Strike(broken.State, by: B).Bonus);
    }

    [Fact]
    public void HittingThroughADefenseOpensTheNextStrike()
    {
        var s = Learn(Scene(), A, Talent(TalentEffectKind.DefendedOpening, 2)); var plain = Strike(s); Assert.Equal(plain.Bonus, Strike(plain.State).Bonus);
        var pressed = Strike(s, 20, DefenseChoice.Dodge); var next = Strike(pressed.State); Assert.Equal(plain.Bonus + 2, next.Bonus); Assert.Equal(plain.Bonus, Strike(next.State).Bonus);
    }

    [Fact]
    public void DodgingRaisesTheGuardAndOpensTheAggressor()
    {
        var s = Learn(Scene(), B, Talent(TalentEffectKind.DodgeGuard, 2), Talent(TalentEffectKind.DodgeOpening, 3)); var before = CombatAttackResolution.Defenses(new(s, Encounter(s), Guid.Empty, null), B).Passive;
        decimal Passive(CampaignState x) => CombatAttackResolution.Defenses(new(x, Encounter(x), Guid.Empty, null), B).Passive;
        var dodged = Strike(s, 2, DefenseChoice.Dodge).State; Assert.Equal(before + 2, Passive(dodged)); Assert.Equal(before, Passive(Strike(s, 2).State)); Assert.Equal(before, Passive(Strike(s, 20, DefenseChoice.Dodge).State));
        CampaignState Turn(CampaignState x) => Do(x, new(CombatAction.EndTurn, ActorId: A));
        var turn = Turn(dodged); Assert.Equal(before, Passive(turn)); var plain = Strike(Turn(s), by: B).Bonus; Assert.Equal(plain + 3, Strike(turn, by: B).Bonus);
    }

    [Fact]
    public void ParryCountersGainADieAndMarginAndOtherCountersDoNot()
    {
        var plain = Feel(Scene(), B, "stance"); var s = Learn(plain, B, Talent(TalentEffectKind.CounterDie, 1), Talent(TalentEffectKind.CounterCritical, 1));
        var bare = Strike(plain, 2, DefenseChoice.Parry, counter: 19); var trained = Strike(s, 2, DefenseChoice.Parry, counter: 19);
        Assert.False(bare.Critical); Assert.True(trained.Critical); Assert.Equal(bare.Dice + 1, trained.Dice);
        var turn = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal((bare.Dice, false), (Strike(turn, 19, by: B).Dice, Strike(turn, 19, by: B).Critical));
    }

    [Fact]
    public void SuccessfulBlocksLeaveLessDamage()
    {
        var s = Scene(shield: true, own: [Punch with { Id = "swing", FixedDamage = [new(DamageType.Physical, 100)] }]); var trained = Learn(s, B, Talent(TalentEffectKind.BlockResidual, .1m)); var natural = Enumerable.Range(2, 18).Last(n => Strike(s, n, DefenseChoice.Block) is var o && o.Final > 0 && o.Final <= o.Gross / 2);
        var bare = Strike(s, natural, DefenseChoice.Block); var blocked = Strike(trained, natural, DefenseChoice.Block); Assert.Equal(Math.Floor(bare.Final * .9m), Math.Floor(blocked.Final)); Assert.Equal(Strike(s).Final, Strike(trained).Final);
    }

    [Fact]
    public void AlternatingUnarmedAttributesAcrossTurnsHelps()
    {
        var other = Punch with { Id = "kick", Attribute = AttributeKind.Speed }; var s = Learn(Scene(own: [Punch, other]), A, Talent(TalentEffectKind.UnarmedAlternation, 2), Talent(TalentEffectKind.UnarmedAlternationDie, 1), Talent(TalentEffectKind.GroundStrike, 2));
        var plain = Strike(s, attack: "kick"); var hit = Round(Strike(s, attack: "punch").State); var alternated = Strike(hit, attack: "kick"); Assert.Equal((plain.Bonus + 2, plain.Dice + 1), (alternated.Bonus, alternated.Dice));
        Assert.Equal(plain.Bonus, Strike(hit, attack: "punch").Bonus); var missed = Strike(Round(Strike(s, 2, attack: "punch").State), attack: "kick"); Assert.Equal((plain.Bonus + 2, plain.Dice), (missed.Bonus, missed.Dice));
        Assert.Equal(plain.Bonus, Strike(Round(hit), attack: "kick").Bonus);
        var down = Feel(s, B, "prone"); var untrained = Strike(Feel(Scene(own: [Punch, other]), B, "prone"), attack: "punch"); Assert.Equal(untrained.Bonus + 2, Strike(down, attack: "punch").Bonus);
    }

    [Fact]
    public void FlankingAndImpulseReadTheSceneNotTheIntention()
    {
        var bare = Scene(distance: 50); var s = Learn(bare, A, Talent(TalentEffectKind.FlankAccuracy, 2), Talent(TalentEffectKind.ImpulseDie, 1)); var plain = Strike(Round(bare)); s = Round(s); bare = Round(bare);
        Assert.Equal(Strike(Feel(bare, B, "flanked")).Bonus + 2, Strike(Feel(s, B, "flanked")).Bonus); Assert.Equal((plain.Bonus, plain.Dice), (Strike(s).Bonus, Strike(s).Dice));
        var half = CombatMovement.Maximum(s, Encounter(s), A) / 2; CampaignState To(decimal x, decimal y = 0) => Do(s, new(CombatAction.Move, ActorId: A, Destination: new(x, y)));
        var rushed = Strike(To(half)); Assert.Equal(plain.Dice + 1, rushed.Dice); Assert.Equal(plain.Dice, Strike(rushed.State).Dice); Assert.Equal(plain.Dice, Strike(To(half * .9m)).Dice);
        // Andar de lado ou para longe não é avançar.
        Assert.Equal(plain.Dice, Strike(To(0, half)).Dice); Assert.Equal(plain.Dice, Strike(To(-half)).Dice);
    }

    [Fact]
    public void HeavyStrikesTradeAccuracyForDamageOnlyWithTwoHands()
    {
        var bare = Scene(hands: 2); var plain = Strike(bare); var s = Learn(bare, A, Heavy, Committed);
        var heavy = Strike(s, 18, heavy: HeavyStrike.Heavy); Assert.Equal((plain.Bonus - 3, plain.Gross * 1.25m), (heavy.Bonus, heavy.Gross));
        var total = Strike(s, 18, heavy: HeavyStrike.Committed); Assert.Equal((plain.Bonus - 5, plain.Gross * 1.5m), (total.Bonus, total.Gross)); Assert.Equal(plain.Gross, Strike(s).Gross);
        string? Refused(CampaignState x, HeavyStrike kind) => CombatEngine.Validate(x, new(CombatAction.Attack, EncounterId: Encounter(x).Id, ActorId: A, TargetId: B, AttackId: "swing", Heavy: kind)).Error;
        Assert.Equal("heavy_strike_unavailable", Refused(bare, HeavyStrike.Heavy)); Assert.Equal("heavy_strike_unavailable", Refused(Learn(bare, A, Heavy), HeavyStrike.Committed)); Assert.Equal("heavy_strike_unavailable", Refused(Learn(Scene(), A, Heavy), HeavyStrike.Heavy));
        Assert.Equal([HeavyStrike.Heavy, HeavyStrike.Committed], CombatTalents.HeavyOptions(s, Encounter(s), A)); Assert.Empty(CombatTalents.HeavyOptions(s, Encounter(s), B));
        Assert.Equal("invalid_combat_command", CombatEngine.Validate(s, new(CombatAction.Dash, EncounterId: Encounter(s).Id, ActorId: A, Heavy: HeavyStrike.Heavy)).Error);
    }

    [Fact]
    public void HeavyBranchesChangeStandingStillProneTargetsShieldsAndBlocks()
    {
        CampaignState Trained(params TalentDefinition[] more) => Learn(Scene(hands: 2, shield: true), A, [Heavy, .. more]); var basic = Strike(Trained(), 18, heavy: HeavyStrike.Heavy);
        var steady = Trained(Talent(TalentEffectKind.HeavySteadyPenalty, 1)); Assert.Equal(basic.Bonus + 2, Strike(steady, 18, heavy: HeavyStrike.Heavy).Bonus);
        Assert.Equal(basic.Bonus, Strike(Do(steady, new(CombatAction.Move, ActorId: A, Destination: new(-1, 0))), 18, heavy: HeavyStrike.Heavy).Bonus);
        var prone = Trained(Talent(TalentEffectKind.HeavyProneDie, 1)); Assert.Equal(basic.Dice, Strike(prone, 18, heavy: HeavyStrike.Heavy).Dice); Assert.Equal(basic.Dice + 1, Strike(Feel(prone, B, "prone"), 18, heavy: HeavyStrike.Heavy).Dice); Assert.Equal(basic.Dice, Strike(Feel(prone, B, "prone"), 18).Dice);
        decimal Guard(CampaignState x) => x.Assets!.Items!.Single(i => i.Id == "guard-b").Integrity;
        decimal Worn(CampaignState x, HeavyStrike kind) => Guard(x) - Guard(Strike(x, 8, DefenseChoice.Block, heavy: kind).State);
        var breaker = Trained(Talent(TalentEffectKind.HeavyWear, 2)); Assert.True(Worn(breaker, HeavyStrike.None) > 0); Assert.Equal(Worn(Trained(), HeavyStrike.Heavy) * 2, Worn(breaker, HeavyStrike.Heavy)); Assert.Equal(Worn(Trained(), HeavyStrike.None), Worn(breaker, HeavyStrike.None));
        // Dano grande de propósito: com pouco, o Bloqueio zera os dois lados e a conta não prova nada.
        CampaignState Big(CampaignState x) => With(x, A, p => p with { Profile = p.Profile with { Attacks = [.. p.Profile.Attacks.Select(a => a with { DamageBonus = 100 })] } });
        var kept = Strike(Big(Trained()), 8, DefenseChoice.Block, heavy: HeavyStrike.Heavy); var pierced = Strike(Big(Trained(Talent(TalentEffectKind.HeavyBlockPierce, .25m))), 8, DefenseChoice.Block, heavy: HeavyStrike.Heavy);
        Assert.True(kept.Final > 0 && pierced.Final > kept.Final); Assert.Equal(Math.Floor(kept.Final + (kept.Gross - kept.Final) * .25m), Math.Floor(pierced.Final));
    }

    [Fact]
    public void BonusActionTalentsReplaceTheMainActionAndRespectTheirUses()
    {
        var dash = Talent(TalentEffectKind.BonusDash, uses: 1); var s = Learn(Scene(), A, dash, Talent(TalentEffectKind.BonusDisengage), Talent(TalentEffectKind.BonusStance, uses: 1)); var free = CombatMovement.Remaining(s, Encounter(s));
        Assert.Equal([CombatAction.Stance, CombatAction.Dash, CombatAction.Disengage], CombatTalents.BonusActions(s, Encounter(s), A));
        var ran = Do(s, new(CombatAction.Dash, ActorId: A, AsBonus: true)); var turn = Encounter(ran).Turn!; Assert.True(turn.MainAvailable); Assert.False(turn.BonusAvailable); Assert.Equal(free * 2, CombatMovement.Remaining(ran, Encounter(ran)));
        string? Error(CampaignState x, CombatAction action, bool bonus = true) => CombatEngine.Validate(x, new(action, EncounterId: Encounter(x).Id, ActorId: A, AsBonus: bonus)).Error;
        Assert.Equal("talent_bonus_action_unavailable", Error(Fresh(ran), CombatAction.Dash)); Assert.Null(Error(Fresh(ran), CombatAction.Dash, false)); Assert.Null(Error(Fresh(Do(Fresh(ran), new(CombatAction.Disengage, ActorId: A, AsBonus: true))), CombatAction.Disengage));
        Assert.Equal("invalid_combat_command", Error(s, CombatAction.EndTurn)); Assert.Equal("talent_bonus_action_unavailable", Error(Scene(), CombatAction.Dash)); var stance = Do(s, new(CombatAction.Stance, ActorId: A, AsBonus: true)); Assert.True(Encounter(stance).Turn!.MainAvailable); Assert.True(Encounter(stance).Turn!.Stance);
    }

    [Fact]
    public void StandingUpAndDifficultTerrainFollowTheTalent()
    {
        var s = Feel(Scene(), A, "prone"); var maximum = CombatMovement.Maximum(s, Encounter(s), A); Assert.Equal(maximum / 2, CombatMovement.StandUpCost(s, Encounter(s), A));
        s = Learn(s, A, Talent(TalentEffectKind.StandUpShare, .25m)); Assert.Equal(maximum / 4, CombatMovement.StandUpCost(s, Encounter(s), A));
        var rough = new SpatialEntity("rough", "Terreno", new(6, 6), new(12, 12, 3), false, false, false, TerrainMultiplier: 2, Public: true, Source: "fixture", ConventionalDifficultTerrain: true); var walk = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(3, 5));
        var arena = SetupArena([rough]); var learned = Learn(arena, A, Talent(TalentEffectKind.IgnoresDifficultTerrain)); Assert.Equal(Plan(SetupArena(), walk).Cost, Plan(learned, walk).Cost); Assert.Equal(Plan(learned, walk).Cost * 2, Plan(arena, walk).Cost);
        // Terreno que o mestre não classificou como convencional continua custando.
        var odd = SetupArena([rough with { ConventionalDifficultTerrain = false }]); Assert.Equal(Plan(arena, walk).Cost, Plan(Learn(odd, A, Talent(TalentEffectKind.IgnoresDifficultTerrain)), walk).Cost);
    }

    [Fact]
    public void CoveringFireProtectsAlliesAndNotTheShooter()
    {
        var bow = Blade(A) with { MasteryId = "bows", Melee = false, WeaponId = null, Dice = [new(1, 10)], ReachMetres = 1000 }; var s = Learn(Scene(own: [bow]), A, Talent(TalentEffectKind.CoveringFire, 2));
        var hit = Strike(s).State; var opening = Assert.Single(Encounter(hit).Participants.Single(p => p.Profile.CharacterId == B).Talents!.Openings!); Assert.Equal((TalentOpeningKind.Covered, A, -2m, (Guid?)A), (opening.Kind, opening.Against, opening.Value, opening.UntilTurnOf));
        // Contra o próprio atirador, nada muda e nada é gasto; no turno seguinte dele, acaba.
        var turn = Do(hit, new(CombatAction.EndTurn, ActorId: A)); var back = Strike(turn, by: B); Assert.Equal(Strike(Do(Strike(Scene(own: [bow])).State, new(CombatAction.EndTurn, ActorId: A)), by: B).Bonus, back.Bonus);
        Assert.NotNull(Encounter(back.State).Participants.Single(p => p.Profile.CharacterId == B).Talents); Assert.Null(Encounter(Round(hit)).Participants.Single(p => p.Profile.CharacterId == B).Talents);
    }

    [Fact]
    public void SheetsWithoutTalentsKeepTheSameSavedState()
    {
        var saved = JsonSerializer.Serialize(Encounter(Strike(Scene(), 2, DefenseChoice.Dodge).State)); foreach (var name in new[] { "Talents", "StartedAt", "ImpulseTaken", "Heavy", "Openings" }) Assert.DoesNotContain($"\"{name}\"", saved);
        foreach (var bad in new[] { Talent(TalentEffectKind.MissOpening), Talent(TalentEffectKind.BlockResidual, 2), Talent(TalentEffectKind.HeavyDamage, 0), Talent(TalentEffectKind.IgnoresDifficultTerrain, 1), Talent(TalentEffectKind.ExposedCritical, .5m) }) Assert.False(SheetCatalog.ValidateStandaloneTalent(bad).IsSuccess);
    }
}
