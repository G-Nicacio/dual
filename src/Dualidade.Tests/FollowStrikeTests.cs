using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class CombatTalentsTests
{
    private static readonly TalentDefinition Offhand = Talent(TalentEffectKind.OffhandShare, .5m);
    private static readonly Guid C = Guid.NewGuid();
    private static FollowStrike[] Offered(CampaignState s) => FollowStrikes.Options(s, Encounter(s), A).Select(o => o.Kind).ToArray();
    private static string? Error(CampaignState s, FollowStrike follow, string attack = "off", bool perk = false) => CombatEngine.Apply(s, Guid.NewGuid(),
        new(CombatAction.Attack, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, AttackId: attack, Follow: follow, UsePerk: perk, Reason: "Fixture")).Error;
    // Um terceiro no encontro, com o time pedido para A e para ele.
    private static CampaignState Third(CampaignState s, string? team = null)
    {
        var body = s.Characters.Single(c => c.Id == B); s = s with { Characters = [.. s.Characters, body with { Id = C, Name = "C" }] };
        var foe = Encounter(s).Participants.Single(p => p.Profile.CharacterId == B); var third = foe with { Profile = foe.Profile with { CharacterId = C, Attacks = [Punch], CounterAttackId = null, ShieldId = null, Team = team } };
        return With(s with { Encounters = [Encounter(s) with { Participants = [.. Encounter(s).Participants, third] }] }, A, p => p with { Profile = p.Profile with { Team = team } });
    }

    [Fact]
    public void TheSecondWeaponStrikesOnceAsABonusActionForItsShare()
    {
        var s = Learn(Scene(second: true), A, Offhand); Assert.Empty(Offered(s)); Assert.Equal("follow_strike_unavailable", Error(s, FollowStrike.SecondWeapon));
        var first = Strike(s); Assert.Equal([FollowStrike.SecondWeapon], Offered(first.State));
        // A mesma arma não serve de segunda, e perk declarado não entra junto.
        Assert.Equal("follow_strike_unavailable", Error(first.State, FollowStrike.SecondWeapon, "swing")); Assert.Equal("follow_strike_unavailable", Error(first.State, FollowStrike.SecondWeapon, perk: true));
        var second = Strike(first.State, attack: "off", follow: FollowStrike.SecondWeapon); var turn = Encounter(second.State).Turn!;
        Assert.Equal((true, false), (turn.MainAvailable, turn.BonusAvailable)); Assert.Equal(first.Gross / 2, second.Gross); Assert.Equal((first.Bonus, first.Dice), (second.Bonus, second.Dice));
        Assert.Empty(Offered(Fresh(second.State))); Assert.Equal("follow_strike_unavailable", Error(Fresh(second.State), FollowStrike.SecondWeapon));
        Assert.Empty(Offered(Strike(Learn(Scene(second: true, hands: 2), A, Offhand)).State));
        // Quem não tem o talento não ganha anotação nenhuma no turno.
        Assert.DoesNotContain("LastStrike", JsonSerializer.Serialize(Strike(Scene(second: true)).State));
        Assert.Null(Encounter(Round(first.State)).Turn!.LastStrike);
    }

    [Fact]
    public void TheSecondWeaponReadsWhatHappenedToTheFirst()
    {
        var s = Learn(Third(Scene(second: true)), A, Offhand, Talent(TalentEffectKind.OffhandSameTarget, 3), Talent(TalentEffectKind.OffhandOtherTarget, 4), Talent(TalentEffectKind.OffhandAfterMiss, 2), Talent(TalentEffectKind.OffhandContrast, 1));
        var hit = Strike(s); var missed = Strike(s, 2).State; decimal Bonus(CampaignState at, Guid? to = null) => Strike(at, attack: "off", follow: FollowStrike.SecondWeapon, to: to).Bonus - hit.Bonus;
        Assert.Equal((3m, 4m, 2m, 4m), (Bonus(hit.State), Bonus(hit.State, C), Bonus(missed), Bonus(missed, C)));
        Assert.Equal(hit.Dice, Strike(hit.State, attack: "off", follow: FollowStrike.SecondWeapon).Dice);
        // Só com tipos de dano diferentes, e com os dois golpes no mesmo alvo.
        var mixed = With(hit.State, A, p => p with { Profile = p.Profile with { Attacks = [.. p.Profile.Attacks.Select(a => a.Id == "off" ? a with { Type = DamageType.Solar } : a)] } });
        Assert.Equal(hit.Dice + 1, Strike(mixed, attack: "off", follow: FollowStrike.SecondWeapon).Dice); Assert.Equal(hit.Dice, Strike(mixed, attack: "off", follow: FollowStrike.SecondWeapon, to: C).Dice);
    }

    [Fact]
    public void BothHitsOpenTheTargetForOneAllyUntilTheNextTurn()
    {
        var talents = new[] { Offhand, Talent(TalentEffectKind.OffhandCross, 2) }; var s = Learn(Third(Scene(second: true), "alfa"), A, talents); var hit = Strike(s).State;
        TalentOpening[] Marks(CampaignState at) => Encounter(at).Participants.Single(p => p.Profile.CharacterId == B).Talents?.Openings ?? [];
        var both = Strike(hit, attack: "off", follow: FollowStrike.SecondWeapon).State; Assert.Equal((TalentOpeningKind.Crossed, 2m), (Assert.Single(Marks(both)).Kind, Marks(both)[0].Value));
        Assert.Empty(Marks(Strike(Strike(s, 2).State, attack: "off", follow: FollowStrike.SecondWeapon).State)); Assert.Empty(Marks(Strike(hit, 2, attack: "off", follow: FollowStrike.SecondWeapon).State));
        // Quem abriu a guarda não aproveita; o aliado aproveita uma vez.
        Assert.Single(Marks(Strike(both).State));
        CampaignState Turn(CampaignState at) => at with { Encounters = [Encounter(at) with { Turn = new(C) }] };
        var plain = Strike(Turn(hit), attack: "punch", by: C, to: B); var ally = Strike(Turn(both), attack: "punch", by: C, to: B);
        Assert.Equal(plain.Bonus + 2, ally.Bonus); Assert.Empty(Marks(ally.State));
    }

    [Fact]
    public void LimitedFollowUpsSpendTheirUseAndFreeOnesKeepTheBonusAction()
    {
        int? Left(CampaignState at, TalentEffectKind kind) => at.Characters.Single(c => c.Id == A).Sheet!.Talents.Single(t => t.DefinitionId == "fx-" + kind).RemainingUses;
        var s = Learn(Scene(second: true), A, Talent(TalentEffectKind.OffhandShare, 1), Talent(TalentEffectKind.OffhandFree, uses: 1)); var first = Strike(s);
        var free = Strike(first.State, attack: "off", follow: FollowStrike.SecondWeaponFree); Assert.True(Encounter(free.State).Turn!.BonusAvailable); Assert.Equal(first.Gross, free.Gross); Assert.Equal(0, Left(free.State, TalentEffectKind.OffhandFree));
        Assert.Equal([FollowStrike.SecondWeapon], Offered(Strike(free.State).State));

        // Livre de verdade: sai mesmo com a ação bônus já gasta.
        Assert.Null(CombatEngine.Apply(Spent(first.State, false), Guid.NewGuid(), new(CombatAction.Attack, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, AttackId: "off", Follow: FollowStrike.SecondWeaponFree, Reason: "Fixture")).Error);
        // Livre de ação, não de corpo: paralisado no meio do turno, ninguém ataca.
        Assert.Equal("combat_action_impossible", CombatEngine.Apply(With(first.State, A, p => p with { Conditions = [new("held", "held", "fixture", Restrictions: ActionRestriction.Body, Remaining: 9)] }), Guid.NewGuid(), new(CombatAction.Attack, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, AttackId: "off", Follow: FollowStrike.SecondWeaponFree, Reason: "Fixture")).Error);

        var retry = Learn(Scene(), A, Talent(TalentEffectKind.SecondAttempt, uses: 1)); Assert.Empty(Offered(Strike(retry).State)); var missed = Strike(retry, 2).State; Assert.Equal([FollowStrike.SecondAttempt], Offered(missed));
        var again = Strike(missed, follow: FollowStrike.SecondAttempt); Assert.Equal(Strike(retry).Gross, again.Gross); Assert.False(Encounter(again.State).Turn!.BonusAvailable); Assert.Equal(0, Left(again.State, TalentEffectKind.SecondAttempt));
        // Com duas armas em uso não é duelo.
        Assert.Empty(Offered(Strike(Learn(Scene(second: true), A, Talent(TalentEffectKind.SecondAttempt, uses: 1)), 2).State));
        foreach (var bad in new[] { Talent(TalentEffectKind.OffhandShare, 1.5m), Talent(TalentEffectKind.OffhandFree), Talent(TalentEffectKind.SecondAttempt), Talent(TalentEffectKind.ComboStrike, .5m) }) Assert.False(TalentEffects.ValidDefinition(bad), bad.Id);
    }

    [Fact]
    public void AnUnarmedSequenceThatHitsAllowsHalfAPunchMore()
    {
        var quick = Punch with { Id = "quick", Attribute = AttributeKind.Speed };
        var s = Learn(Scene(own: [Punch, quick]), A, Talent(TalentEffectKind.UnarmedAlternation, 2), Talent(TalentEffectKind.ComboStrike, .5m, 1));
        var opened = Strike(s, attack: "punch").State; Assert.Empty(Offered(opened)); var next = Round(opened);
        Assert.Empty(Offered(Strike(next, attack: "punch").State)); var sequence = Strike(next, attack: "quick"); Assert.Equal([FollowStrike.Combo], Offered(sequence.State));
        var combo = Strike(sequence.State, attack: "quick", follow: FollowStrike.Combo); Assert.Equal(sequence.Gross / 2, combo.Gross); Assert.False(Encounter(combo.State).Turn!.BonusAvailable);
        Assert.Empty(Offered(Fresh(combo.State)));
    }

    [Fact]
    public void TwoWeaponsInStanceParryBetter()
    {
        decimal Parry(CampaignState s) => CombatAttackResolution.Defenses(new CombatSession(s, Encounter(s), Guid.NewGuid(), []), A).Parry;
        var guard = Talent(TalentEffectKind.DualGuard, 2); var s = Learn(Scene(second: true), A, guard); var plain = Parry(s);
        Assert.Equal(plain + 2, Parry(Feel(s, A, "stance"))); Assert.Equal(plain, Parry(Feel(Learn(Scene(), A, guard), A, "stance"))); Assert.Equal(plain, Parry(Feel(Scene(second: true), A, "stance")));
    }
}
