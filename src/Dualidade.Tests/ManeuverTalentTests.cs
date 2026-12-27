using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class CombatTalentsTests
{
    private static CampaignState Allow(CampaignState s) => With(s, A, p => p with { Profile = p.Profile with { ManeuverApprovals = [.. Enum.GetValues<ManeuverKind>().SelectMany(k => Encounter(s).Participants.Where(x => x.Profile.CharacterId != A).Select(x => new ManeuverApproval(k, x.Profile.CharacterId, "Fixture")))] } });
    private static CombatChange Tactic(ManeuverKind kind, TalentManeuver talent = TalentManeuver.None, FeintUse feint = FeintUse.Accuracy, bool unanswered = false, Position3? destination = null, bool projected = false, Guid? to = null) =>
        new(CombatAction.Maneuver, ActorId: A, TargetId: to ?? B, Maneuver: kind, Talent: talent, Feint: feint, Unanswered: unanswered, Destination: destination, Projected: projected, Reason: "Fixture");
    private static string? Refusal(CampaignState s, CombatChange c) => CombatEngine.Apply(s, Guid.NewGuid(), c with { EncounterId = Encounter(s).Id }).Error;
    // Sem mexer no orçamento do turno. O dado de dano da projeção, quando existe, vem por último.
    private static CampaignState Try(CampaignState s, CombatChange plan, int mine = 20, int theirs = 2, DefenseChoice? defense = null)
    {
        var pending = Do(s, plan);
        var answer = new CombatChange(CombatAction.React, EncounterId: Encounter(s).Id, ActorId: plan.TargetId, Defense: defense ?? (plan.Maneuver == ManeuverKind.Feint ? DefenseChoice.None : DefenseChoice.Strength), Reason: "Fixture");
        foreach (var extra in new[] { 0, 1 })
            if (CombatEngine.Apply(pending, Guid.NewGuid(), answer with { PhysicalRolls = [new(20, mine), new(20, theirs), .. Enumerable.Repeat(new DiceRoll(10, 5), extra)] }) is { IsSuccess: true } done) return done.Value!;
        return Do(pending, answer with { PhysicalRolls = [new(20, mine), new(20, theirs)] });
    }
    private static Participant Who(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id);
    private static bool Is(CampaignState s, Guid id, string condition) => (Who(s, id).Conditions ?? []).Any(c => c.DefinitionId == condition);
    private static (bool Main, bool Bonus) Budget(CampaignState s) => (Encounter(s).Turn!.MainAvailable, Encounter(s).Turn!.BonusAvailable);
    private static CampaignState Spent(CampaignState s, bool bonus = true) => s with { Encounters = [Encounter(s) with { Turn = Encounter(s).Turn! with { MainAvailable = false, BonusAvailable = bonus } }] };
    private static TalentManeuver[] Open(CampaignState s) => TalentManeuvers.Options(s, Encounter(s), A).Select(o => o.Kind).ToArray();
    private static int? Uses(CampaignState s, TalentEffectKind kind, Guid? who = null) => s.Characters.Single(c => c.Id == (who ?? A)).Sheet!.Talents.Single(t => t.DefinitionId == "fx-" + kind).RemainingUses;

    [Fact]
    public void QuickFeintCostsABonusActionAndOnlyLastsThisTurn()
    {
        var s = Allow(Scene()); var plain = Strike(s).Bonus; Assert.Equal("talent_maneuver_unavailable", Refusal(s, Tactic(ManeuverKind.Feint, TalentManeuver.QuickFeint)));
        var known = Learn(s, A, Talent(TalentEffectKind.QuickFeint)); Assert.Equal([TalentManeuver.QuickFeint], Open(known)); Assert.Equal("talent_maneuver_unavailable", Refusal(known, Tactic(ManeuverKind.Trip, TalentManeuver.QuickFeint)));
        var feinted = Try(known, Tactic(ManeuverKind.Feint, TalentManeuver.QuickFeint)); Assert.Equal((true, false), Budget(feinted)); Assert.Equal(plain + 3, Strike(feinted).Bonus); Assert.Equal(plain, Strike(Round(feinted)).Bonus);
        // A finta comum continua custando a principal e valendo até o próximo turno.
        var common = Try(known, Tactic(ManeuverKind.Feint)); Assert.Equal((false, true), Budget(common)); Assert.Equal(plain + 3, Strike(Round(common)).Bonus);
        Assert.Equal(plain + 5, Strike(Try(Learn(s, A, Talent(TalentEffectKind.QuickFeint), Talent(TalentEffectKind.FeintBonus, 5)), Tactic(ManeuverKind.Feint, TalentManeuver.QuickFeint))).Bonus);
        Assert.Equal(plain, Strike(Try(known, Tactic(ManeuverKind.Feint, TalentManeuver.QuickFeint), 2, 20)).Bonus);
        Assert.Empty(Open(Spent(known, false)));
    }

    [Fact]
    public void AFeintCanTradeItsAccuracyForAnotherOpening()
    {
        var s = Allow(Scene(reach: 2, shield: true, own: [Punch with { Id = "swing", ReachMetres = 2, FixedDamage = [new(DamageType.Physical, 40)] }])); var plain = Strike(s).Bonus; var blocked = Strike(s, 8, DefenseChoice.Block);
        Assert.Equal("talent_maneuver_unavailable", Refusal(s, Tactic(ManeuverKind.Feint, feint: FeintUse.Slip))); Assert.Equal("talent_maneuver_unavailable", Refusal(s, Tactic(ManeuverKind.Feint, feint: FeintUse.Pierce))); Assert.Equal("talent_maneuver_unavailable", Refusal(s, Tactic(ManeuverKind.Feint, unanswered: true)));
        s = Learn(s, A, Talent(TalentEffectKind.FeintSlip), Talent(TalentEffectKind.FeintPierce, .25m), Talent(TalentEffectKind.FeintUnanswered, uses: 1)); Assert.Equal(3, TalentManeuvers.Extras(s, A).Length);
        var slip = Try(s, Tactic(ManeuverKind.Feint, feint: FeintUse.Slip)); Assert.Equal(plain, Strike(slip).Bonus);
        // Sair de perto do enganado não abre oportunidade; de quem não caiu na finta, abre.
        var away = new CombatChange(CombatAction.Move, ActorId: A, Destination: new(-3)); Assert.NotNull(Encounter(Do(s, away)).Pending); Assert.Null(Encounter(Do(slip, away)).Pending);
        var pierce = Try(s, Tactic(ManeuverKind.Feint, feint: FeintUse.Pierce)); var through = Strike(pierce, 8, DefenseChoice.Block); Assert.Equal(blocked.Gross, through.Gross); Assert.True(through.Final > blocked.Final); Assert.Equal(blocked.Final, Strike(through.State, 8, DefenseChoice.Block).Final);
        // Sem defesa: o golpe seguinte resolve na hora, e só ele. Falhar na finta não gasta o uso.
        Assert.Equal(1, Uses(Try(s, Tactic(ManeuverKind.Feint, unanswered: true), 2, 20), TalentEffectKind.FeintUnanswered));
        var open = Try(s, Tactic(ManeuverKind.Feint, unanswered: true)); Assert.Equal(0, Uses(open, TalentEffectKind.FeintUnanswered)); var hit = new CombatChange(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", Reason: "Fixture");
        Assert.NotNull(Encounter(Do(Fresh(s), hit)).Pending); var after = Do(Fresh(open), hit); Assert.Null(Encounter(after).Pending); Assert.NotNull(Encounter(Do(Fresh(after), hit)).Pending);
    }

    private static readonly DefinitionPin Leap = new("salto", V);
    // O alvo salta para fora do golpe: a ação já foi paga e nada é rolado.
    private static CampaignState Dodge(CampaignState s, CombatChange attack)
    {
        s = Do(s, attack); var e = Encounter(s); Assert.NotNull(e.Pending); s = s with { Encounters = [e with { Pending = e.Pending! with { RacialResponse = new(RacialCapabilityKind.Przeskok, e.Pending.ReactorId, Leap, Evaded: true) } }] };
        s = Do(s, new(CombatAction.React, ActorId: e.Pending.ReactorId)); Assert.Null(Encounter(s).Pending); Assert.Equal("attack_evaded", Encounter(s).Events!.Last(x => x.Kind is "attack" or "attack_evaded").Kind); return s;
    }
    private static CombatChange Swing(string id = "swing", FollowStrike follow = FollowStrike.None, Guid? to = null, HeavyStrike heavy = HeavyStrike.None) => new(CombatAction.Attack, ActorId: A, TargetId: to ?? B, AttackId: id, Follow: follow, Heavy: heavy, Reason: "Fixture");

    [Fact]
    public void AnEvadedFollowUpIsSpentAndNeverComesBack()
    {
        // Varredura: escapou, acabou. A abertura não serve para outro alvo nem para o mesmo.
        var s = Learn(Third(Scene(hands: 2)), A, Heavy, Talent(TalentEffectKind.Sweep, .5m)); var first = Strike(s, heavy: HeavyStrike.Heavy).State;
        var swept = Dodge(first, Swing(follow: FollowStrike.Sweep, to: C, heavy: HeavyStrike.Heavy)); Assert.Empty(Offered(swept)); Assert.Equal("follow_strike_unavailable", Refusal(swept, Swing(follow: FollowStrike.Sweep, to: C, heavy: HeavyStrike.Heavy)));
        // Recusado antes de pagar: a abertura continua inteira.
        Assert.NotNull(Refusal(first, Swing(follow: FollowStrike.Sweep, heavy: HeavyStrike.Heavy))); Assert.Equal([FollowStrike.Sweep], Offered(first));
        // Varrer todos: gasta um uso só, e quem escapou não é alvo de novo.
        var wide = Strike(Strike(Learn(Third(Scene(hands: 2)), A, Heavy, Talent(TalentEffectKind.Sweep, .5m), Talent(TalentEffectKind.SweepAll, uses: 1)), heavy: HeavyStrike.Heavy).State, heavy: HeavyStrike.Heavy, follow: FollowStrike.Sweep, to: C).State;
        var fourth = Guid.NewGuid(); wide = wide with { Characters = [.. wide.Characters, wide.Characters.Single(c => c.Id == C) with { Id = fourth }], Encounters = [Encounter(wide) with { Participants = [.. Encounter(wide).Participants, Who(wide, C) with { Profile = Who(wide, C).Profile with { CharacterId = fourth } }] }] };
        var all = Dodge(wide, Swing(follow: FollowStrike.SweepAll, to: fourth, heavy: HeavyStrike.Heavy)); Assert.Equal(0, Uses(all, TalentEffectKind.SweepAll)); Assert.Equal("follow_strike_unavailable", Refusal(all, Swing(follow: FollowStrike.SweepAll, to: fourth, heavy: HeavyStrike.Heavy)));
        // Arma dividida: a primeira metade evitada ainda deixa a segunda, contra outro alvo; a segunda evitada encerra.
        var pair = Strike(Learn(Third(Scene(second: true)), A, Talent(TalentEffectKind.OffhandShare, 1), Talent(TalentEffectKind.SplitStrike, .5m))).State;
        var half = Dodge(pair, Swing("off", FollowStrike.SplitFirst)); Assert.Equal((false, 1), (Encounter(half).Turn!.BonusAvailable, Offered(half).Length)); Assert.Equal("follow_strike_unavailable", Refusal(half, Swing("off", FollowStrike.SplitSecond))); Assert.Equal("follow_strike_unavailable", Refusal(Fresh(half), Swing("off", FollowStrike.SplitFirst, C)));
        var done = Dodge(half, Swing("off", FollowStrike.SplitSecond, C)); Assert.Empty(Offered(Fresh(done))); Assert.Equal("follow_strike_unavailable", Refusal(Fresh(done), Swing("off", FollowStrike.SplitSecond, C)));
    }

    [Fact]
    public void AnEvadedAttackIsNeitherAHitNorAMiss()
    {
        // Uma arma só: errar abre a nova tentativa, ser evitado não. E o golpe evitado toma o lugar do erro anterior.
        var s = Learn(Scene(), A, Talent(TalentEffectKind.SecondAttempt, uses: 1)); var missed = Strike(s, 2).State; Assert.Equal([FollowStrike.SecondAttempt], Offered(missed));
        Assert.Empty(Offered(Dodge(s, Swing()))); Assert.Empty(Offered(Fresh(Dodge(Fresh(missed), Swing()))));
        // Duas armas: o ataque aconteceu, então a segunda pode seguir, sem o bônus de acerto nem o de erro.
        var two = Learn(Scene(second: true), A, Offhand, Talent(TalentEffectKind.OffhandSameTarget, 3), Talent(TalentEffectKind.OffhandAfterMiss, 2)); var plain = Strike(Scene(second: true)).Bonus;
        Assert.Equal(plain, Strike(Dodge(two, Swing()), attack: "off", follow: FollowStrike.SecondWeapon).Bonus);
        // As manobras de quem acertou também são do último golpe.
        var fist = Learn(Allow(Scene(own: [Blade(A), Punch])), A, Talent(TalentEffectKind.UnarmedTrip)); var hit = Strike(fist, attack: "punch").State; Assert.Equal([TalentManeuver.UnarmedTrip], Open(Fresh(hit))); Assert.Empty(Open(Fresh(Dodge(Fresh(hit), Swing()))));
    }

    [Fact]
    public void CheckmateDeniesTheTargetOnceAndNobodyElse()
    {
        var talents = new[] { Talent(TalentEffectKind.FeintUnanswered, uses: 1) }; TalentOpening[] Marks(CampaignState at) => [.. (Who(at, A).Talents?.Openings ?? []).Where(o => o.Kind == TalentOpeningKind.Unanswered)];
        CampaignState Ready(CampaignState at) => Fresh(Try(Learn(at, A, talents), Tactic(ManeuverKind.Feint, unanswered: true)));
        var gun = new CombatAttack("gun", "Disparo", "fixture", V, AttributeKind.Precision, [new(1, 10)], MasteryId: "firearms", MasteryRank: 5, Melee: false, ReachMetres: 100, Cost: CombatCost.Main);
        CampaignState Armed(CampaignState at) => With(Third(at) with { Characters = [.. Third(at).Characters.Select(c => c.Id == C ? c with { Sheet = c.Sheet! with { Masteries = [new("firearms", 5, 0)] } } : c)] }, C, p => p with { Profile = p.Profile with { Attacks = [gun] } });
        // Sem terceiro, resolve na hora.
        var alone = Do(Ready(Allow(Scene())), Swing()); Assert.Null(Encounter(alone).Pending); Assert.Empty(Marks(alone)); Assert.Equal(0, Who(alone, B).ReactionsUsed);
        // Com um terceiro capaz de interromper, só ele é perguntado; o alvo não ganha defesa e a marca só sai quando o golpe é pago.
        var s = Armed(Allow(Scene())); s = s with { Encounters = [Encounter(s) with { Order = [A, B, C] }] }; var open = Ready(s); var asked = Do(open, Swing()); Assert.Equal(C, Encounter(asked).Pending!.ReactorId); Assert.Single(Marks(asked));
        Assert.NotNull(Refusal(asked, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Block)));
        var passed = Do(asked, new(CombatAction.React, ActorId: C)); Assert.Null(Encounter(passed).Pending); Assert.Equal((0, 0), (Who(passed, B).ReactionsUsed, Marks(passed).Length)); Assert.Single(Encounter(passed).Events!, x => x.Kind == "attack");
        // O disparo continua dele, e o golpe volta sem devolver a defesa ao alvo.
        var shot = Do(asked, new(CombatAction.InterruptShot, ActorId: C, AttackId: "gun")); shot = Do(shot, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 2)])); while (Encounter(shot).Pending is { } still) { Assert.NotEqual(B, still.ReactorId); shot = Do(shot, new(CombatAction.React, ActorId: still.ReactorId)); }
        Assert.Equal((1, 0, 0), (Who(shot, C).ReactionsUsed, Who(shot, B).ReactionsUsed, Marks(shot).Length));
        // O golpe seguinte volta a ser defensável.
        Assert.Contains(B, Encounter(Do(Fresh(passed), Swing())).Pending!.Priority!.Order);
        // Golpear outra pessoa é o próximo ataque: ela se defende, a marca sai ao pagar e o golpe seguinte no alvo da finta é comum.
        var elsewhere = Do(open, Swing(to: C)); Assert.Equal(C, Encounter(elsewhere).Pending!.ReactorId); Assert.Single(Marks(elsewhere)); Assert.Single(Marks(Do(elsewhere, new(CombatAction.CancelPending, Reason: "Fixture"))));
        var wasted = elsewhere; while (Encounter(wasted).Pending is { } asks) wasted = Do(wasted, new(CombatAction.React, ActorId: asks.ReactorId)); Assert.Empty(Marks(wasted)); Assert.Contains(B, Encounter(Do(Fresh(wasted), Swing())).Pending!.Priority!.Order);
        // Recusado antes de pagar não gasta.
        Assert.NotNull(Refusal(open, Swing("nao-existe", to: C))); Assert.Single(Marks(open));
        // Cancelado antes de pagar, a marca fica.
        Assert.Single(Marks(Do(asked, new(CombatAction.CancelPending, Reason: "Fixture"))));
    }

    [Fact]
    public void TheSourceThatPaysIsTheOneThatSetsTheNumber()
    {
        static TalentDefinition Source(TalentEffectKind kind, decimal value, string id) => Talent(kind, value, 1) with { Id = id, Name = id };
        CampaignState Left(CampaignState at, Guid who, string id, int uses) => at with { Characters = [.. at.Characters.Select(c => c.Id == who ? c with { Sheet = c.Sheet! with { Talents = [.. c.Sheet.Talents.Select(t => t.DefinitionId == id ? t with { RemainingUses = uses } : t)] } } : c)] };
        int? Of(CampaignState at, Guid who, string id) => at.Characters.Single(c => c.Id == who).Sheet!.Talents.Single(t => t.DefinitionId == id).RemainingUses;
        // Golpe a mais da sequência: a metade está gasta, então vale o quarto, e é dele que sai o uso.
        var quick = Punch with { Id = "quick", Attribute = AttributeKind.Speed }; TalentDefinition half = Source(TalentEffectKind.ComboStrike, .5m, "metade"), quarter = Source(TalentEffectKind.ComboStrike, .25m, "quarto");
        var ready = Strike(Round(Strike(Learn(Scene(own: [Punch, quick]), A, Talent(TalentEffectKind.UnarmedAlternation, 2), half, quarter), attack: "punch").State), attack: "quick");
        var first = Strike(ready.State, attack: "quick", follow: FollowStrike.Combo); Assert.Equal((ready.Gross / 2, 0, 1), (first.Gross, Of(first.State, A, "metade"), Of(first.State, A, "quarto")));
        var second = Strike(Left(ready.State, A, "metade", 0), attack: "quick", follow: FollowStrike.Combo); Assert.Equal((ready.Gross / 4, 0, 0), (second.Gross, Of(second.State, A, "metade"), Of(second.State, A, "quarto")));
        Assert.Empty(Offered(Left(Left(ready.State, A, "metade", 0), A, "quarto", 0)));
        // Bloqueio reforçado: a mesma conta do lado de quem se defende.
        half = Source(TalentEffectKind.BlockHalving, .5m, "metade"); quarter = Source(TalentEffectKind.BlockHalving, .25m, "quarto");
        var known = Learn(Scene(shield: true, own: [Punch with { Id = "swing", FixedDamage = [new(DamageType.Physical, 60)] }]), B, half, quarter);
        CampaignState Block(CampaignState at, bool halve = true) => Do(Do(at, Swing()), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Block, HalveBlocked: halve, PhysicalRolls: [new(20, 8), new(10, 5)]));
        decimal Final(CampaignState at) => Encounter(at).Events!.Last(e => e.Kind == "attack").Damage!.Final; var plain = Final(Block(known, false));
        var strong = Block(known); Assert.InRange(Final(strong), plain * .5m - 1, plain * .5m + 1); Assert.Equal((0, 1), (Of(strong, B, "metade"), Of(strong, B, "quarto")));
        var weak = Block(Left(known, B, "metade", 0)); Assert.InRange(Final(weak), plain * .75m - 1, plain * .75m + 1); Assert.Equal((0, 0), (Of(weak, B, "metade"), Of(weak, B, "quarto")));
    }

    [Fact]
    public void TheDuelMasterFeintsForFreeAgainstWhoeverWasAttackedLastTurn()
    {
        var s = Learn(Allow(Scene()), A, Talent(TalentEffectKind.FreeFeint)); Assert.Empty(Open(s)); var hit = Strike(s, 2).State; Assert.Empty(Open(hit)); var next = Round(hit); Assert.Equal([TalentManeuver.FreeFeint], Open(next));
        var free = Try(next, Tactic(ManeuverKind.Feint, TalentManeuver.FreeFeint)); Assert.Equal((true, true), Budget(free)); Assert.Empty(Open(free)); Assert.Equal("talent_maneuver_unavailable", Refusal(free, Tactic(ManeuverKind.Feint, TalentManeuver.FreeFeint))); Assert.Empty(Open(Round(next)));
    }

    [Fact]
    public void ChallengeFavoursOneRivalUntilItEnds()
    {
        var s = Learn(Third(Scene()), A, Talent(TalentEffectKind.Challenge, 2)); var plain = Strike(s).Bonus; var challenge = new CombatChange(CombatAction.Challenge, ActorId: A, TargetId: B);
        Assert.Equal("talent_maneuver_unavailable", Refusal(Third(Scene()), challenge)); Assert.Equal("talent_maneuver_unavailable", Refusal(s, challenge with { TargetId = null })); Assert.Equal("talent_maneuver_unavailable", Refusal(s, challenge with { TargetId = A }));
        var on = Do(s, challenge); Assert.Equal((true, false), Budget(on)); Assert.Equal((plain + 2, plain - 2), (Strike(on).Bonus, Strike(on, to: C).Bonus)); Assert.Equal("talent_maneuver_unavailable", Refusal(Fresh(on), challenge)); Assert.Equal(plain + 2, Strike(Round(on)).Bonus);
        var off = Do(on, challenge with { TargetId = null }); Assert.Equal((plain, plain), (Strike(off).Bonus, Strike(off, to: C).Bonus)); Assert.Null(Who(off, A).Talents);
    }

    [Fact]
    public void AnUnarmedHitOpensOneGrappleAndOneTrip()
    {
        var s = Learn(Allow(Scene(own: [Blade(A), Punch])), A, Talent(TalentEffectKind.UnarmedGrapple), Talent(TalentEffectKind.UnarmedTrip)); Assert.Empty(Open(s)); Assert.Empty(Open(Spent(Strike(s).State))); Assert.Empty(Open(Spent(Strike(s, 2, attack: "punch").State)));
        var hit = Spent(Strike(s, attack: "punch").State); Assert.Equal([TalentManeuver.UnarmedGrapple, TalentManeuver.UnarmedTrip], Open(hit));
        var held = Try(hit, Tactic(ManeuverKind.Grapple, TalentManeuver.UnarmedGrapple)); Assert.True(Is(held, B, "grappled")); Assert.Equal((false, false), Budget(held)); Assert.Equal([TalentManeuver.UnarmedTrip], Open(Spent(held)));
        // Tentar e falhar também gasta a abertura.
        var failed = Try(hit, Tactic(ManeuverKind.Trip, TalentManeuver.UnarmedTrip), 2, 20); Assert.False(Is(failed, B, "prone")); Assert.Equal([TalentManeuver.UnarmedGrapple], Open(Spent(failed)));
        Assert.Empty(Open(Round(hit)));
    }

    [Fact]
    public void HoldingSomeoneChangesWhatFollows()
    {
        var s = Allow(Scene(own: [Blade(A), Punch])); CampaignState Hold(CampaignState at) => Try(at, Tactic(ManeuverKind.Grapple));
        var hard = new[] { Talent(TalentEffectKind.EscapeHardship, 3) }; bool Escapes(CampaignState at, int mine)
        {
            var turn = Do(With(Hold(at), B, p => p with { Profile = p.Profile with { ManeuverApprovals = [new(ManeuverKind.Escape, A, "Fixture")] } }), new(CombatAction.EndTurn, ActorId: A));
            var pending = Do(turn, new(CombatAction.Maneuver, ActorId: B, TargetId: A, Maneuver: ManeuverKind.Escape, Reason: "Fixture"));
            return Encounter(Do(pending, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, mine), new(20, 10)], Reason: "Fixture"))) is var after && !(after.Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? []).Any(c => c.DefinitionId == "grappled");
        }
        var tight = Learn(s, A, hard); Assert.Equal((true, false, true), (Escapes(s, 12), Escapes(tight, 12), Escapes(tight, 14)));

        // Livre, uma vez por turno, contra quem já está agarrado.
        var trip = Learn(s, A, Talent(TalentEffectKind.HeldTrip)); Assert.Empty(Open(Strike(trip, attack: "punch").State)); var hit = Spent(Strike(Hold(trip), attack: "punch").State, false); Assert.Equal([TalentManeuver.HeldTrip], Open(hit));
        var down = Try(hit, Tactic(ManeuverKind.Trip, TalentManeuver.HeldTrip)); Assert.True(Is(down, B, "prone")); Assert.Empty(Open(Strike(down, attack: "punch").State));

        // Agarrado não tem deslocamento para levantar. Com o talento a recusa diz o que falta: escapar. Solto, levanta.
        CampaignState Floor(CampaignState at) => Do(Fresh(Try(Fresh(Hold(at)), Tactic(ManeuverKind.Trip))), new(CombatAction.EndTurn, ActorId: A)); var stand = new CombatChange(CombatAction.StandUp, ActorId: B);
        Assert.Equal("insufficient_movement", Refusal(Floor(s), stand)); var pinned = Floor(Learn(s, A, Talent(TalentEffectKind.HeldStaysDown))); Assert.Equal("held_on_the_ground", Refusal(pinned, stand));
        Assert.Null(Refusal(With(pinned, B, p => p with { Conditions = [.. p.Conditions!.Where(c => c.DefinitionId != "grappled")] }), stand));
    }

    [Fact]
    public void AProjectionHurtsLikeAPunchAndCanThrow()
    {
        var s = Allow(Scene(own: [Blade(A), Punch])); decimal Hp(CampaignState at) => at.Characters.Single(c => c.Id == B).Sheet!.CurrentHp!.Value;
        var known = Learn(s, A, Talent(TalentEffectKind.ProjectionDamage), Talent(TalentEffectKind.ProjectionThrow, 2)); var held = Fresh(Try(known, Tactic(ManeuverKind.Grapple)));
        var down = Try(held, Tactic(ManeuverKind.Trip)); Assert.Equal(Strike(s, attack: "punch").Final, Hp(held) - Hp(down)); Assert.Equal(new Position3(1), Who(down, B).Profile.Position);
        // Quem não está agarrado cai sem dano, e falhar não machuca.
        Assert.Equal(Hp(known), Hp(Try(known, Tactic(ManeuverKind.Trip)))); Assert.Equal(Hp(held), Hp(Try(held, Tactic(ManeuverKind.Trip), 2, 20)));
        Assert.Equal(new Position3(3), Who(Try(held, Tactic(ManeuverKind.Trip, destination: new(3), projected: true)), B).Profile.Position); Assert.Equal("invalid_forced_destination", Refusal(held, Tactic(ManeuverKind.Trip, destination: new(4), projected: true)));
        Assert.Equal("talent_maneuver_unavailable", Refusal(known, Tactic(ManeuverKind.Trip, destination: new(3), projected: true))); Assert.Equal("talent_maneuver_unavailable", Refusal(s, Tactic(ManeuverKind.Trip, destination: new(3), projected: true)));
    }

    [Fact]
    public void SupremacyGrapplesAndThenTripsWithoutActions()
    {
        var s = Learn(Allow(Third(Scene(own: [Blade(A), Punch]))), A, Talent(TalentEffectKind.Supremacy, uses: 1)); var hit = Spent(Strike(s, attack: "punch").State, false); Assert.Equal([TalentManeuver.SupremeGrapple], Open(hit)); Assert.Equal("talent_maneuver_unavailable", Refusal(hit, Tactic(ManeuverKind.Trip, TalentManeuver.SupremeTrip)));
        var trip = Tactic(ManeuverKind.Trip, TalentManeuver.SupremeTrip); var grapple = Tactic(ManeuverKind.Grapple, TalentManeuver.SupremeGrapple);
        var held = Try(hit, grapple); Assert.Equal(0, Uses(held, TalentEffectKind.Supremacy)); Assert.Equal([TalentManeuver.SupremeTrip], Open(held));
        // Gravar e reler no meio da sequência não a abre nem a fecha.
        CampaignState Reload(CampaignState at) => JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(at))!;
        var down = Try(Reload(held), trip); Assert.True(Is(down, B, "prone") && Is(down, B, "grappled")); Assert.Empty(Open(down)); Assert.Empty(Open(Spent(Strike(down, attack: "punch").State)));
        // Falhou em agarrar: o uso saiu e não há derrubada livre.
        var failed = Reload(Try(hit, grapple, 2, 20)); Assert.Equal(0, Uses(failed, TalentEffectKind.Supremacy)); Assert.Empty(Open(failed)); Assert.Equal("talent_maneuver_unavailable", Refusal(failed, trip));
        // Qualquer coisa no meio encerra: mover, atacar, encerrar a Postura. Outro alvo também não serve, nem quem já se soltou.
        Assert.Equal("talent_maneuver_unavailable", Refusal(held, trip with { TargetId = C }));
        foreach (var between in new[] { new CombatChange(CombatAction.Move, ActorId: A, Destination: new(0, .5m)), new(CombatAction.Stance, ActorId: A), new(CombatAction.Help, ActorId: A, TargetId: B) })
        { var gone = Do(Fresh(held), between); Assert.Empty(Open(gone)); Assert.Equal("talent_maneuver_unavailable", Refusal(gone, trip)); }
        var spent = CombatActionRules.PrepareTurnAction(Fresh(held), held.Revision, Encounter(held).Id, A, CombatCost.Main); Assert.True(spent.IsSuccess, spent.Error); Assert.Empty(Open(spent.Value!));
        Assert.Empty(Open(With(held, B, p => p with { Conditions = [] })));
        // O que o mestre registra no alvo não é ação de quem agarrou.
        Assert.Equal([TalentManeuver.SupremeTrip], Open(Do(held, new(CombatAction.AddCondition, TargetId: B, Condition: new("marca", "marca", "Fixture", Remaining: 2), Reason: "Fixture"))));
    }

    [Fact]
    public void AHeavyHitTripsOrPushesAndAFirmBlockHolds()
    {
        var talents = new[] { Heavy, Talent(TalentEffectKind.HeavyTrip), Talent(TalentEffectKind.HeavyPush, 2) }; var s = Learn(Allow(Scene(hands: 2, shield: true)), A, talents); Assert.Empty(Open(Spent(Strike(s).State)));
        var hit = Spent(Strike(s, heavy: HeavyStrike.Heavy).State); Assert.Equal([TalentManeuver.HeavyTrip, TalentManeuver.HeavyPush], Open(hit));
        var push = Tactic(ManeuverKind.Push, TalentManeuver.HeavyPush, destination: new(3)); var pushed = Try(hit, push); Assert.Equal(new Position3(3), Who(pushed, B).Profile.Position); Assert.Equal((false, true), Budget(pushed)); Assert.Equal([TalentManeuver.HeavyTrip], Open(pushed));
        Assert.Equal("invalid_forced_destination", Refusal(hit, push with { Destination = new(4) })); Assert.NotNull(Refusal(Do(hit, push), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Speed, PhysicalRolls: [new(20, 20), new(20, 2)], Reason: "Fixture")));
        // Quem bloqueou firme cai, mas não sai do lugar por aquele golpe.
        var firm = Learn(s, B, Talent(TalentEffectKind.BlockStands)); Assert.Equal([TalentManeuver.HeavyTrip], Open(Spent(Strike(firm, 8, DefenseChoice.Block, heavy: HeavyStrike.Heavy).State)));
        Assert.Equal([TalentManeuver.HeavyTrip, TalentManeuver.HeavyPush], Open(Spent(Strike(firm, heavy: HeavyStrike.Heavy).State)));
    }

    [Fact]
    public void ASweepRepeatsTheHeavyStrikeAroundTheFighter()
    {
        var sweep = Talent(TalentEffectKind.Sweep, .5m); var all = Talent(TalentEffectKind.SweepAll, uses: 1); var s = Learn(Third(Scene(hands: 2)), A, Heavy, sweep); Assert.Empty(Offered(Strike(s).State));
        var first = Strike(s, heavy: HeavyStrike.Heavy); Assert.Equal([FollowStrike.Sweep], Offered(first.State)); Assert.Equal("follow_strike_unavailable", Error(Fresh(first.State), FollowStrike.Sweep, "swing"));
        var second = Strike(first.State, heavy: HeavyStrike.Heavy, follow: FollowStrike.Sweep, to: C); Assert.Equal(first.Gross / 2, second.Gross); Assert.Equal((true, true), Budget(second.State)); Assert.Empty(Offered(second.State));
        // A varredura não gasta ação nenhuma, nem repete o alvo.
        CombatChange At(Guid who, FollowStrike follow) => new(CombatAction.Attack, ActorId: A, TargetId: who, AttackId: "swing", Heavy: HeavyStrike.Heavy, Follow: follow, Reason: "Fixture");
        Assert.Equal("follow_strike_unavailable", Refusal(first.State, At(B, FollowStrike.Sweep))); Assert.Null(Refusal(Spent(first.State, false), At(C, FollowStrike.Sweep)));
        var wide = Strike(Learn(Third(Scene(hands: 2)), A, Heavy, sweep, all), heavy: HeavyStrike.Heavy).State; Assert.Equal("follow_strike_unavailable", Refusal(wide, At(C, FollowStrike.SweepAll)));
        var swept = Strike(wide, heavy: HeavyStrike.Heavy, follow: FollowStrike.Sweep, to: C).State; Assert.Equal([FollowStrike.SweepAll], Offered(swept)); Assert.Equal(1, Uses(swept, TalentEffectKind.SweepAll));
        foreach (var struck in new[] { B, C }) Assert.Equal("follow_strike_unavailable", Refusal(swept, At(struck, FollowStrike.SweepAll)));
    }

    [Fact]
    public void TheSecondWeaponSplitsBetweenTwoTargets()
    {
        var s = Learn(Third(Scene(second: true)), A, Talent(TalentEffectKind.OffhandShare, 1), Talent(TalentEffectKind.SplitStrike, .5m)); var first = Strike(s); Assert.Equal([FollowStrike.SecondWeapon, FollowStrike.SplitFirst], Offered(first.State));
        var one = Strike(first.State, attack: "off", follow: FollowStrike.SplitFirst); Assert.Equal(first.Gross / 2, one.Gross); Assert.False(Encounter(one.State).Turn!.BonusAvailable); Assert.Equal([FollowStrike.SplitSecond], Offered(one.State)); Assert.Equal("follow_strike_unavailable", Error(one.State, FollowStrike.SplitSecond));
        var two = Strike(one.State, attack: "off", follow: FollowStrike.SplitSecond, to: C); Assert.Equal(first.Gross / 2, two.Gross); Assert.Empty(Offered(two.State));
    }

    [Fact]
    public void AChargePassesByAndAPerfectParryGivesTheReactionBack()
    {
        // O contrato é um só: aparou, a reação daquele Aparo volta, uma vez por descanso. Tanto faz quantas ainda restam.
        var parry = Learn(Feel(Scene(), B, "stance"), B, Talent(TalentEffectKind.ParryRecovery, uses: 1)); (int, int?) After(CampaignState at, int natural = 2, DefenseChoice defense = DefenseChoice.Parry)
        { var done = Strike(at, natural, defense, counter: natural == 2 && defense == DefenseChoice.Parry ? 2 : 0).State; return (Who(done, B).ReactionsUsed, Uses(done, TalentEffectKind.ParryRecovery, B)); }
        foreach (var (limit, used) in new[] { (1, 0), (2, 0), (2, 1), (3, 0), (3, 1) })
        {
            var s = With(parry, B, p => p with { ReactionsUsed = used, Profile = p.Profile with { ReactionCapacity = limit } });
            Assert.Equal((used, 0), After(s)); Assert.Equal((used + 1, 1), After(s, 20)); if (limit > 1 && used == 0) Assert.Equal((1, 1), After(s, 2, DefenseChoice.Dodge));
            var again = Strike(s, 2, DefenseChoice.Parry, counter: 2).State; Assert.Equal((used + 1, 0), After(again)); Assert.Equal(limit, Who(again, B).ReactionLimit);
        }
    }

    [Fact]
    public void AShortStepAfterAttackingOnlyCoversItsMetres()
    {
        var bow = Punch with { Id = "bow", MasteryId = "bows", Melee = false, ReachMetres = 1000 }; var s = Scene(own: [Blade(A), bow], reach: 1);
        CombatChange Go(decimal x) => new(CombatAction.Move, ActorId: A, Destination: new(x)); bool Stopped(CampaignState at, decimal x) => Encounter(Do(at, Go(x))).Pending is not null;
        Assert.True(Stopped(Strike(s).State, -1)); var recoil = Learn(s, A, Talent(TalentEffectKind.RecoilStep, 2)); var shot = Strike(recoil, attack: "bow").State;
        // Só depois de atirar; corpo a corpo, não.
        Assert.True(Stopped(recoil, -1)); Assert.False(Stopped(shot, -1)); Assert.True(Stopped(Fresh(Strike(recoil).State), -1));
        // Passou dos 2 m, de uma vez ou em pedaços, volta a oportunidade. O próximo turno começa sem o passo.
        Assert.True(Stopped(shot, -3)); var near = Do(shot, Go(-2)); Assert.False(Stopped(Do(near, Go(0)), 0.5m)); Assert.True(Stopped(Do(near, Go(0)), -1)); Assert.True(Stopped(Round(shot), -1));
        // O passo entre alvos não executa: precisaria do segundo ataque declarado antes de andar.
        var dance = Talent(TalentEffectKind.DanceStep, 2); Assert.False(TalentEffects.ValidDefinition(dance)); Assert.Equal("talent_executor_unavailable", TalentExecutorRules.SetAuthorization(s with { TalentCatalog = [dance] }, new(dance.Id, dance.Version), A, "Fixture", true).Error);
    }

    [Fact]
    public void TrippingOrDefeatingGivesMovementBackOnce()
    {
        var s = Learn(Allow(Scene(own: [Punch])), A, Talent(TalentEffectKind.MovementRecovery, .5m)); decimal Left(CampaignState at) => CombatMovement.Remaining(at, Encounter(at)); var full = Left(s); var maximum = CombatMovement.Maximum(s, Encounter(s), A);
        Assert.Equal(full, Left(Try(s, Tactic(ManeuverKind.Trip)))); var moved = Do(Tired(s, B), new(CombatAction.Move, ActorId: A, Destination: new(0, 2))); moved = Do(moved, new(CombatAction.Move, ActorId: A, Destination: new(0, 0))); var spent = full - Left(moved);
        var tripped = Try(moved, Tactic(ManeuverKind.Trip)); Assert.Equal(Left(moved) + Math.Min(spent, maximum / 2), Left(tripped)); Assert.Equal(Left(tripped), Left(Try(Fresh(tripped), Tactic(ManeuverKind.Trip)))); Assert.Equal(Left(moved), Left(Try(moved, Tactic(ManeuverKind.Trip), 2, 20)));
        var weak = moved with { Characters = moved.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { CurrentHp = 0.1m } } : c).ToList() };
        weak = With(weak, A, p => p with { Profile = p.Profile with { Attacks = [Punch with { FixedDamage = [new(DamageType.Physical, 40)] }] } }); Assert.Equal(Left(moved) + Math.Min(spent, maximum / 2), Left(Strike(weak, attack: "punch").State)); Assert.Equal(Left(moved), Left(Strike(moved, attack: "punch").State));
    }

    [Fact]
    public void AReinforcedBlockHalvesWhatPassesAndSpendsOnlyWhenItHolds()
    {
        var s = Scene(shield: true, own: [Punch with { Id = "swing", FixedDamage = [new(DamageType.Physical, 60)] }]); var known = Learn(s, B, Talent(TalentEffectKind.BlockHalving, .5m, 1));
        var hit = new CombatChange(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", Reason: "Fixture"); Result<CampaignState> Answer(CampaignState at, int natural, DefenseChoice defense, bool halve = true) =>
            CombatEngine.Apply(Do(at, hit), Guid.NewGuid(), new(CombatAction.React, EncounterId: Encounter(at).Id, ActorId: B, Defense: defense, HalveBlocked: halve, PhysicalRolls: [new(20, natural), new(10, 5)], Reason: "Fixture"));
        decimal Final(CampaignState at) => Encounter(at).Events!.Last(e => e.Kind == "attack").Damage!.Final; var plain = Final(Answer(known, 8, DefenseChoice.Block, false).Value!); Assert.True(plain > 1);
        var held = Answer(known, 8, DefenseChoice.Block).Value!; Assert.InRange(Final(held), Math.Floor(plain / 2) - 1, Math.Ceiling(plain / 2)); Assert.Equal(0, Uses(held, TalentEffectKind.BlockHalving, B));
        // Bloqueio vencido não gasta; sem talento, sem uso ou com outra defesa, recusa.
        var broken = Answer(known, 20, DefenseChoice.Block); Assert.Equal(1, Uses(broken.Value!, TalentEffectKind.BlockHalving, B));
        Assert.Equal("talent_defense_unavailable", Answer(s, 8, DefenseChoice.Block).Error); Assert.Equal("talent_defense_unavailable", Answer(Fresh(held), 8, DefenseChoice.Block).Error); Assert.Equal("talent_defense_unavailable", Answer(known, 8, DefenseChoice.Dodge).Error);
        Assert.Equal("talent_defense_unavailable", Refusal(known, hit with { HalveBlocked = true }));
    }

    [Fact]
    public void ManeuverTalentsLeaveNoTraceForAnyoneElse()
    {
        var json = JsonSerializer.Serialize(Encounter(Strike(Scene(own: [Blade(A), Punch]), attack: "punch").State)); foreach (var name in new[] { "LastHit", "HeldTripUsed", "FreeFeintUsed", "Challenge", "Duel\"", "Projected", "Unanswered", "TalentMovement", "HalveBlocked", "\"Feint\"" }) Assert.DoesNotContain(name, json);
        foreach (var bad in new[] { Talent(TalentEffectKind.FeintPierce, 1.5m), Talent(TalentEffectKind.Sweep, 0), Talent(TalentEffectKind.SplitStrike, 2), Talent(TalentEffectKind.Supremacy), Talent(TalentEffectKind.SweepAll), Talent(TalentEffectKind.FeintUnanswered), Talent(TalentEffectKind.ParryRecovery) }) Assert.False(TalentEffects.ValidDefinition(bad), bad.Id);
    }
}
