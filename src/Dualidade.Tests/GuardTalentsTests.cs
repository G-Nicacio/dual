using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.ArenaExecutionTests;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class CombatTalentsTests
{
    private static readonly Guid Ally = Guid.Parse("00000000-0000-4000-8000-0000000000c1");
    // B ataca A; Ally está ao lado de A, no mesmo grupo e com o escudo na mão.
    private static CampaignState Trio(decimal guard = 2, string team = "um")
    {
        var shield = new ItemModel("guard", V, "Escudo", ItemKind.Shield, "fixture", true, WeightKg: 1, MaximumIntegrity: 1000, Defense: new("shield", 0, 4, 0, 0));
        var state = new CampaignState(Guid.NewGuid(), "Trio sintético", 0, [], [new(A, "A", "", "", "", true, null, Sheet: Sheet()), new(B, "B", "", "", "", true, null, Sheet: Sheet()), new(Ally, "C", "", "", "", true, null, Sheet: Sheet())],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new(Catalog: new(Items: [shield]), Items: [new("piece", "guard", V, "Escudo", Ally, "mão", null, 1000, WeightKg: 1)]));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Trio", Reason: "Fixture", Profiles: [
            Profile(A, x: 1) with { Team = "um" }, Profile(B, x: 0) with { Team = "dois" }, Profile(Ally, x: guard) with { Team = team, ShieldId = "piece" }]), "seed"); Assert.True(created.IsSuccess, created.Error);
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 5), new(20, 20), new(20, 1)]));
    }
    private static CampaignState Assault(CampaignState s) => Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
    private static Participant P(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id);
    private static decimal Hp(CampaignState s, Guid id) => s.Characters.Single(c => c.Id == id).Sheet!.CurrentHp!.Value;
    private static CampaignState Wound(CampaignState s, Guid id, decimal hp) => s with { Characters = [.. s.Characters.Select(c => c.Id == id ? c with { Sheet = c.Sheet! with { CurrentHp = hp } } : c)] };

    [Fact]
    public void AGuardianBlocksForTheAllyWithTheirOwnShieldAndReaction()
    {
        var talent = Talent(TalentEffectKind.AllyBlock); var plain = Assault(Trio()); Assert.Null(Encounter(plain).Pending!.Priority);
        var s = Assault(Learn(Trio(), Ally, talent)); while (Encounter(s).Pending!.ReactorId != Ally) s = Do(s, new(CombatAction.React, ActorId: A));
        s = Do(s, new(CombatAction.GuardAlly, ActorId: Ally)); while (Encounter(s).Pending is not null) s = Do(s, new(CombatAction.React, ActorId: A));
        Assert.Equal((1, 0), (P(s, Ally).ReactionsUsed, P(s, A).ReactionsUsed)); Assert.Contains(Encounter(s).Events!, e => e.Kind == "ally_guarded");
        // O alvo continua sendo A: o que sobra do Bloqueio é dele, e o guardião não perde HP.
        var hit = Encounter(s).Events!.Last(e => e.Kind == "attack"); Assert.Equal(A, hit.TargetId); Assert.Equal(Hp(Trio(), Ally), Hp(s, Ally));
        // Longe, de outro grupo ou depois de o alvo se defender, ninguém é perguntado.
        Assert.Null(Encounter(Assault(Learn(Trio(guard: 5), Ally, talent))).Pending!.Priority); Assert.Null(Encounter(Assault(Learn(Trio(team: "tres"), Ally, talent))).Pending!.Priority);
        var own = Assault(Learn(Trio(), Ally, talent)); if (Encounter(own).Pending!.ReactorId == A) Assert.Null(Encounter(Do(own, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.Dodge))).Pending);
    }

    [Fact]
    public void HelpingToGuardRaisesTheDefenseAgainstOneAttack()
    {
        var s = Learn(Trio(), Ally, Talent(TalentEffectKind.GuardingHelp, 3)); var e = Encounter(s);
        s = s with { Encounters = [e with { Turn = e.Turn! with { CharacterId = Ally } }] }; var help = new CombatChange(CombatAction.Help, EncounterId: e.Id, ActorId: Ally, TargetId: A, UseTalent: true);
        Assert.Equal("talent_use_unavailable", CombatEngine.Validate(s, help with { TargetId = B }).Error);
        Assert.Equal("talent_use_unavailable", CombatEngine.Validate(s with { TalentExecutorAuthorizations = [] }, help).Error);
        var helped = Do(s, help); Assert.Null(P(helped, A).HelpedBy); Assert.Contains(P(helped, A).Talents!.Openings!, o => o is { Kind: TalentOpeningKind.Shielded, Value: 3 });
        e = Encounter(helped); helped = Assault(helped with { Encounters = [e with { Turn = e.Turn! with { CharacterId = B, MainAvailable = true } }] }); helped = Do(helped, new(CombatAction.React, ActorId: A));
        Assert.DoesNotContain(P(helped, A).Talents?.Openings ?? [], o => o.Kind == TalentOpeningKind.Shielded);
        // Sem declarar o talento, continua a ajuda de sempre.
        Assert.Equal(Ally, P(Do(s, help with { UseTalent = false }), A).HelpedBy);
    }

    [Fact]
    public void ASuccessfulDodgeMovesWithoutOpeningAnOpportunity()
    {
        var s = Do(Learn(Scene(), B, Talent(TalentEffectKind.EvasiveStep, 2)), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing"));
        var dodge = new CombatChange(CombatAction.React, EncounterId: Encounter(s).Id, ActorId: B, Defense: DefenseChoice.Dodge, Destination: new(3));
        Assert.Equal("insufficient_movement", CombatEngine.Validate(s, dodge with { Destination = new(3.5m) }).Error); Assert.Equal("talent_defense_unavailable", CombatEngine.Validate(s, dodge with { Defense = DefenseChoice.None }).Error);
        var away = Do(s, dodge with { PhysicalRolls = [new(20, 1)] }); Assert.Equal(3, P(away, B).Profile.Position.X); Assert.Null(Encounter(away).Pending);
        // Acertado, fica onde estava.
        Assert.Equal(1, P(Do(s, dodge with { PhysicalRolls = [new(20, 19), new(10, 1)] }), B).Profile.Position.X);
    }

    private static CampaignState Heavily() => Scene(own: [Attack()]);

    [Fact]
    public void IndomitableHoldsAtOneHitPointOnce()
    {
        var talent = Talent(TalentEffectKind.Indomitable, uses: 1); var s = Wound(Learn(Heavily(), B, talent), B, 3);
        var held = Strike(s, attack: "hit").State; Assert.Equal(1, Hp(held, B)); Assert.Equal(0, held.Characters[1].Sheet!.Talents[0].RemainingUses);
        Assert.Equal(0, Hp(Strike(held, attack: "hit").State, B)); Assert.Equal(0, Hp(Strike(Wound(Heavily(), B, 3), attack: "hit").State, B));
        // Golpe que não derrubaria não gasta o uso.
        Assert.Equal(1, Strike(Learn(Heavily(), B, talent), attack: "hit").State.Characters[1].Sheet!.Talents[0].RemainingUses);
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(1, 1)]
    [InlineData(12, 0)]
    public void TheFirstFailedDeathSaveIsIgnoredOnce(int natural, int failures)
    {
        CampaignState Dying(CampaignState s) => s with { Encounters = [Encounter(s) with { ZeroHpPolicy = false }], Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { CurrentHp = 0, Resources = c.Sheet.Resources! with { Health = c.Sheet.Resources.Health! with { Life = LifeState.Dying } } } } : c)] };
        var s = Do(Dying(Learn(Scene(), A, Talent(TalentEffectKind.DeathGrace, uses: 1))), new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, natural)]));
        Assert.Equal(failures, s.Characters[0].Sheet!.Resources!.Health!.DeathFailures); Assert.Equal(natural < 10 ? 0 : 1, s.Characters[0].Sheet!.Talents[0].RemainingUses);
    }

    [Fact]
    public void ASupernaturalAttackThatMissesIsRolledAgainOnce()
    {
        var s = Learn(Scene(), A, Talent(TalentEffectKind.SupernaturalRetry, uses: 1)); var policy = new EnergyPolicy("relic", "Relíquia", V, EnergyCategory.Relic, 0, Source: "fixture");
        s = s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Resources = c.Sheet.Resources! with { Policies = [policy] } } } : c)] };
        var relic = Blade(A) with { EnergyPolicyIds = ["relic"] }; Assert.True(GuardTalents.Supernatural(s, s.Characters[0].Sheet!, relic));
        Assert.False(GuardTalents.Supernatural(s, s.Characters[0].Sheet!, Blade(A))); Assert.False(GuardTalents.Supernatural(s with { Characters = [] }, s.Characters[1].Sheet!, relic));
    }

    [Fact]
    public void LeavingReachMayMeetBothWeapons()
    {
        var talent = Talent(TalentEffectKind.TwinOpportunity, .5m, 1); var s = Learn(Scene(second: true), A, talent); s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = With(s, A, p => p with { Profile = p.Profile with { Attacks = [.. p.Profile.Attacks.Select(a => a with { ReachMetres = 2 })] } }); s = Do(s, new(CombatAction.Move, ActorId: B, Destination: new(5)));
        var pending = Encounter(s).Pending; Assert.NotNull(pending); Assert.True(GuardTalents.TwinReady(s, Encounter(s), pending));
        var twin = new CombatChange(CombatAction.React, EncounterId: Encounter(s).Id, ActorId: A, AttackId: "swing", Defense: DefenseChoice.Opportunity, UseTalent: true);
        var both = Do(s, twin with { PhysicalRolls = [new(20, 15), new(10, 6), new(20, 15), new(10, 6)] }); var hits = Encounter(both).Events!.Where(e => e.Damage is not null).TakeLast(2).ToArray();
        Assert.Equal(hits[0].Damage!.Gross / 2, hits[1].Damage!.Gross); Assert.Equal(1, P(both, A).ReactionsUsed); Assert.Equal(0, both.Characters[0].Sheet!.Talents[0].RemainingUses);
        Assert.Single(Encounter(Do(s, twin with { UseTalent = false, PhysicalRolls = [new(20, 15), new(10, 6)] })).Events!, e => e.Damage is not null);
        Assert.Equal("talent_use_unavailable", CombatEngine.Validate(s with { TalentExecutorAuthorizations = [] }, twin).Error);
    }

    [Theory]
    [InlineData(4.8, true)]
    [InlineData(9, false)]
    public void PushingIntoAWallOffersAFreeTrip(double wall, bool offered)
    {
        var s = SetupArena([new("wall", "Parede", new((decimal)wall, 5), new(.4m, 6, 4), Source: "fixture", Public: true)], Profile(B, x: 2) with { Position = new(2, 5) });
        s = Learn(s, A, Talent(TalentEffectKind.ImpactTrip)); s = Do(s, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Push, Destination: new(4, 5)));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 20), new(20, 1)]));
        Assert.Equal(offered, TalentManeuvers.Options(s, Encounter(s), A).Any(o => o.Kind == TalentManeuver.ImpactTrip));
    }
}
