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
        var s = Learn(Allow(Scene(own: [Blade(A), Punch])), A, Talent(TalentEffectKind.Supremacy, uses: 1)); var hit = Spent(Strike(s, attack: "punch").State, false); Assert.Equal([TalentManeuver.SupremeGrapple], Open(hit)); Assert.Equal("talent_maneuver_unavailable", Refusal(hit, Tactic(ManeuverKind.Trip, TalentManeuver.SupremeTrip)));
        var held = Try(hit, Tactic(ManeuverKind.Grapple, TalentManeuver.SupremeGrapple)); Assert.Equal(0, Uses(held, TalentEffectKind.Supremacy)); Assert.Equal([TalentManeuver.SupremeTrip], Open(held));
        var down = Try(held, Tactic(ManeuverKind.Trip, TalentManeuver.SupremeTrip)); Assert.True(Is(down, B, "prone") && Is(down, B, "grappled")); Assert.Empty(Open(down)); Assert.Empty(Open(Spent(Strike(down, attack: "punch").State)));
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
        var parry = Learn(Feel(Scene(), B, "stance"), B, Talent(TalentEffectKind.ParryRecovery, uses: 1)); var last = With(parry, B, p => p with { ReactionsUsed = 8 });
        var saved = Strike(last, 2, DefenseChoice.Parry, counter: 2).State; Assert.Equal((8, 0), (Who(saved, B).ReactionsUsed, Uses(saved, TalentEffectKind.ParryRecovery, B)));
        // Com reação sobrando, ou sem aparar, o uso fica guardado.
        Assert.Equal(1, Uses(Strike(parry, 2, DefenseChoice.Parry, counter: 2).State, TalentEffectKind.ParryRecovery, B)); Assert.Equal(1, Uses(Strike(last, 20, DefenseChoice.Parry).State, TalentEffectKind.ParryRecovery, B)); Assert.Equal(9, Who(Strike(With(Feel(Scene(), B, "stance"), B, p => p with { ReactionsUsed = 8 }), 2, DefenseChoice.Parry, counter: 2).State, B).ReactionsUsed);
    }

    [Fact]
    public void AShortStepAfterAttackingOnlyCoversItsMetres()
    {
        var bow = Punch with { Id = "bow", MasteryId = "bows", Melee = false, ReachMetres = 1000 }; var s = Scene(own: [Blade(A), bow], reach: 1);
        CombatChange Go(decimal x) => new(CombatAction.Move, ActorId: A, Destination: new(x)); bool Stopped(CampaignState at, decimal x) => Encounter(Do(at, Go(x))).Pending is not null;
        Assert.True(Stopped(Strike(s).State, -1)); var dance = Learn(s, A, Talent(TalentEffectKind.DanceStep, 2)); var recoil = Learn(s, A, Talent(TalentEffectKind.RecoilStep, 2));
        // Cada talento segue o seu tipo de ataque, e antes de atacar nenhum vale.
        Assert.True(Stopped(dance, -1)); Assert.False(Stopped(Fresh(Strike(dance).State), -1)); Assert.True(Stopped(Fresh(Strike(dance, attack: "bow").State), -1)); Assert.False(Stopped(Strike(recoil, attack: "bow").State, -1)); Assert.True(Stopped(Fresh(Strike(recoil).State), -1));
        // O passo corpo a corpo é entre golpes: sem outro ataque a fazer, sair abre oportunidade como sempre.
        Assert.True(Stopped(Strike(dance).State, -1));
        // Passou dos 2 m, de uma vez ou em pedaços, volta a oportunidade. O próximo turno começa sem o passo.
        Assert.True(Stopped(Fresh(Strike(dance).State), -3)); var near = Do(Fresh(Strike(dance).State), Go(-2)); Assert.False(Stopped(Do(near, Go(0)), 0.5m)); Assert.True(Stopped(Do(near, Go(0)), -1)); Assert.True(Stopped(Round(Fresh(Strike(dance).State)), -1));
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
