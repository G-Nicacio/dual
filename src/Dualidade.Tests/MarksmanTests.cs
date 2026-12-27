using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.ArenaExecutionTests;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class MarksmanTests
{
    // Nomes e IDs sintéticos: a regra segue o efeito tipado, não o texto do catálogo.
    private static TalentDefinition Talent(TalentEffectKind kind, decimal? value = null, int? uses = null, params string[] needs) => new("fx-" + kind, "Talento " + kind, "Fixture", 1, 1, needs,
        "Fixture", "fixture", "1", true, true, uses, [new(kind, "Fixture", value)], uses is null ? RechargeKind.None : RechargeKind.Short);
    private static readonly TalentDefinition Aim = Talent(TalentEffectKind.Aim, 2), Moving = Talent(TalentEffectKind.MovingShot, 2), Partial = Talent(TalentEffectKind.AimIgnoresPartialCover),
        High = Talent(TalentEffectKind.AimIgnoresHighCover), Margin = Talent(TalentEffectKind.AimCriticalMargin, 1), Still = Talent(TalentEffectKind.AimByMovement), Free = Talent(TalentEffectKind.AimAfterMove, uses: 1);

    private static CampaignState Learn(CampaignState s, params TalentDefinition[] talents)
    {
        s = s with { TalentCatalog = talents, TalentRevisionHistory = [], TalentExecutorAuthorizations = [] };
        foreach (var t in talents) s = TalentExecutorRules.SetAuthorization(s, new(t.Id, t.Version), A, "fixture", true).Value!;
        return s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Talents = talents.Select(t => new TalentAcquisition(t.Id, t.Version, t.Cost, null, t.MaxUses, t.MaxUses, t.RestRecharge)).ToArray() } } : c).ToList() };
    }
    private static CampaignState Armed(CampaignState s, string family = "bows", bool melee = false, AccuracyRule[]? rules = null)
    {
        var e = Encounter(s);
        return s with { Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [.. p.Profile.Attacks.Select(a => a with { Melee = melee, MasteryId = family, ReachMetres = 1000, AccuracyRules = rules })] } } : p)] }] };
    }
    private static CampaignState Scene(params TalentDefinition[] talents) => Learn(Armed(Setup(pb: Profile(B, x: 500))), talents);
    private static CampaignState Take(CampaignState s, AimPayment payment = AimPayment.Bonus) => Do(s, new(CombatAction.Aim, ActorId: A, AimPayment: payment));
    private static string? Refusal(CampaignState s, AimPayment payment = AimPayment.Bonus) => CombatEngine.Validate(s, new(CombatAction.Aim, EncounterId: Encounter(s).Id, ActorId: A, AimPayment: payment)).Error;
    private static CampaignState Walk(CampaignState s, decimal share) => Do(s, new(CombatAction.Move, ActorId: A, Destination: new(CombatMovement.Maximum(s, Encounter(s), A) * share, 0)));
    private static CampaignState Shoot(CampaignState s)
    {
        var id = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks[0].Id;
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: id));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None)); return s;
    }
    private static decimal Bonus(CampaignState s) { var last = Encounter(s).Events!.Last(e => e.Kind == "attack"); return last.AttackTotal!.Value - last.Natural!.Value; }
    private static CampaignState Again(CampaignState s) { var e = Encounter(s); return s with { Encounters = [e with { Turn = e.Turn! with { MainAvailable = true, BonusAvailable = true } }] }; }

    [Fact]
    public void AimHelpsOnlyTheNextShotAndCostsTheBonusAction()
    {
        var s = Scene(Aim); var plain = Bonus(Shoot(s)); var aimed = Take(s);
        Assert.False(Encounter(aimed).Turn!.BonusAvailable); Assert.True(Encounter(aimed).Turn!.MainAvailable); Assert.Equal("already_aiming", Refusal(Again(aimed)));
        var shot = Shoot(aimed); Assert.Equal(plain + 2, Bonus(shot)); Assert.Null(Encounter(shot).Turn!.AimedAt); Assert.Equal(plain, Bonus(Shoot(Again(shot))));
        Assert.Equal("combat_action_unavailable", Refusal(shot)); Assert.Null(Refusal(Again(shot)));
    }

    [Fact]
    public void MovingAfterAimingLosesItAndStandingStillKeepsIt()
    {
        var s = Scene(Aim); var plain = Bonus(Shoot(s));
        var moved = Walk(Take(s), .1m); Assert.False(MarksmanRules.Aiming(Encounter(moved), A)); Assert.Equal(plain, Bonus(Shoot(moved)));
        Assert.Equal(plain + 2, Bonus(Shoot(Take(Walk(s, .1m))))); Assert.Null(Refusal(Again(moved)));
    }

    [Fact]
    public void AimNeedsTheAuthorizedTalentAndARangedWeapon()
    {
        var s = Scene(Aim); Assert.Null(Refusal(s)); Assert.Equal("aim_unavailable", Refusal(Scene())); Assert.Equal("aim_unavailable", Refusal(s with { TalentExecutorAuthorizations = [] }));
        Assert.Equal("aim_requires_ranged_weapon", Refusal(Armed(s, melee: true))); Assert.Equal("aim_requires_ranged_weapon", Refusal(Armed(s, "thrown")));
        foreach (var family in new[] { "crossbows", "firearms" }) Assert.Null(Refusal(Armed(s, family)));
        Assert.Equal("aim_unavailable", Refusal(s, AimPayment.Movement)); Assert.Equal("aim_unavailable", Refusal(s, AimPayment.AfterMove)); Assert.Equal("aim_unavailable", Refusal(s, (AimPayment)9));
        Assert.Equal([AimPayment.Bonus], MarksmanRules.Options(s, Encounter(s), A)); Assert.Empty(MarksmanRules.Options(s, Encounter(s), B));
        Assert.DoesNotContain("AimedAt", JsonSerializer.Serialize(Encounter(s).Turn)); Assert.DoesNotContain("AimPayment", JsonSerializer.Serialize(new CombatChange(CombatAction.Aim)));
    }

    [Fact]
    public void AimingWithTheRemainingMovementKeepsTheBonusActionAndEndsMovement()
    {
        var s = Scene(Aim, Still); var plain = Bonus(Shoot(s));
        var half = Take(Walk(s, .5m), AimPayment.Movement); var turn = Encounter(half).Turn!;
        Assert.True(turn.BonusAvailable); Assert.Equal(0, CombatMovement.Remaining(half, Encounter(half))); Assert.Equal(plain + 2, Bonus(Shoot(half)));
        Assert.Equal("insufficient_movement", Refusal(Walk(s, .51m), AimPayment.Movement));
        // Correr depois não devolve o que foi renunciado.
        half = Do(half, new(CombatAction.Dash, ActorId: A)); Assert.Equal(0, CombatMovement.Remaining(half, Encounter(half)));
    }

    [Fact]
    public void FreeAimNeedsHalfTheMovementAndOneUse()
    {
        var s = Scene(Aim, Free); var plain = Bonus(Shoot(s)); Assert.Equal("aim_unavailable", Refusal(Walk(s, .49m), AimPayment.AfterMove));
        var aimed = Take(Walk(s, .5m), AimPayment.AfterMove); Assert.True(Encounter(aimed).Turn!.BonusAvailable);
        Assert.Equal(0, aimed.Characters.Single(c => c.Id == A).Sheet!.Talents.Single(t => t.DefinitionId == Free.Id).RemainingUses);
        var shot = Shoot(aimed); Assert.Equal(plain + 2, Bonus(shot)); Assert.Equal("aim_unavailable", Refusal(Again(shot), AimPayment.AfterMove));
    }

    [Fact]
    public void MovingShotHelpsTheFirstShotAfterHalfTheMovement()
    {
        var s = Scene(Moving); var first = Shoot(s); var plain = Bonus(first); Assert.False(Encounter(first).Turn!.MovingShotTaken);
        // Um tiro parado antes de andar não gasta o benefício.
        var walked = Shoot(Walk(Again(first), .5m)); Assert.Equal(plain + 2, Bonus(walked)); Assert.Equal(plain, Bonus(Shoot(Again(walked)))); Assert.Equal(plain, Bonus(Shoot(Walk(s, .49m))));
        var blade = Armed(Walk(s, .5m), "long-blades", true); Assert.False(Encounter(Shoot(blade)).Turn!.MovingShotTaken);
        // Junto de Mirar, os dois somam.
        Assert.Equal(plain + 4, Bonus(Shoot(Take(Walk(Scene(Aim, Moving), .5m)))));
    }

    [Fact]
    public void WeaponBonusForAimedShotsNeedsTheAim()
    {
        var s = Armed(Scene(Aim), rules: [new(AccuracyCondition.Aimed, 1)]); var plain = Bonus(Shoot(s)); Assert.Equal(plain + 3, Bonus(Shoot(Take(s))));
        Assert.Equal(plain, Bonus(Shoot(Armed(Scene(Aim)))));
    }

    // Menor resultado natural que acerta: a diferença entre duas cenas é exatamente o que mudou.
    private static (int Hit, int Critical) Thresholds(CampaignState s)
    {
        var (hit, critical) = (21, 21); var id = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks[0].Id;
        for (var natural = 20; natural >= 2; natural--)
        {
            var next = s.Arena is null ? Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: id)) : Execute(s, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: id)); var e = Encounter(next);
            var session = new CombatSession(next, e, Guid.NewGuid(), [new(20, natural), .. Enumerable.Repeat(new DiceRoll(10, 5), 8)]);
            try { CombatAttackResolution.Resolve(session, e.Pending!.Plan, DefenseChoice.None); } catch (InvalidOperationException) { continue; }
            var last = session.Encounter.Events!.Last(x => x.Kind == "attack"); if (last.Hit == true) hit = natural; if (last.Critical == true) critical = natural;
        }
        return (hit, critical);
    }

    [Theory]
    [InlineData(2, false, false, 2)]
    [InlineData(2, true, false, 0)]
    [InlineData(5, true, false, 5)]
    [InlineData(5, true, true, 0)]
    [InlineData(2, false, true, 0)]
    public void AimedShotsIgnoreOnlyTheCoverTheTalentNames(int cover, bool partial, bool high, int left)
    {
        CampaignState Range(int bonus) => Learn(Armed(SetupArena(bonus == 0 ? [] : [new("low", "Mureta", new(5, 5), new(.5m, 3, 3), false, false, false, CoverBonus: bonus, Public: true, Source: "fixture")])),
            [Aim, .. partial ? new[] { Partial } : [], .. high ? new[] { High } : []]);
        Assert.Equal(cover, Thresholds(Range(cover)).Hit - Thresholds(Range(0)).Hit); Assert.Equal(left, Thresholds(Take(Range(cover))).Hit - Thresholds(Take(Range(0))).Hit);
    }

    [Fact]
    public void WalkingInTheArenaAlsoLosesTheAim()
    {
        var s = Take(Learn(Armed(SetupArena()), Aim)); Assert.True(MarksmanRules.Aiming(Encounter(s), A));
        s = Execute(s, new(ArenaAction.Move, ActorId: A, Destination: new(2, 5))); Assert.False(MarksmanRules.Aiming(Encounter(s), A));
    }

    [Fact]
    public void AimedShotsWidenTheCriticalMargin()
    {
        var s = Scene(Aim, Margin); Assert.Equal(20, Thresholds(s).Critical); Assert.Equal(19, Thresholds(Take(s)).Critical); Assert.Equal(20, Thresholds(Take(Scene(Aim))).Critical);
    }

    [Fact]
    public void DefinitionsWithMeaninglessNumbersAreRefused()
    {
        foreach (var good in new[] { Aim, Moving, Partial, High, Margin, Still, Free }) Assert.True(SheetCatalog.ValidateStandaloneTalent(good).IsSuccess);
        foreach (var bad in new[] { Talent(TalentEffectKind.Aim), Talent(TalentEffectKind.Aim, 0), Talent(TalentEffectKind.Aim, 1.5m), Talent(TalentEffectKind.MovingShot, 21), Talent(TalentEffectKind.AimIgnoresPartialCover, 2), Talent(TalentEffectKind.AimAfterMove) })
            Assert.False(SheetCatalog.ValidateStandaloneTalent(bad).IsSuccess);
        ItemModel Gun(string family) => new("w", "1", "Arma", ItemKind.Weapon, "fixture", true, Weapon: new(family, [new(1, 6)], [AttributeKind.Precision], 30, 2), Mechanics: new(Accuracy: [new(AccuracyCondition.Aimed, 1)]));
        Assert.True(ItemMechanicsRules.Valid(Gun("bows"))); Assert.False(ItemMechanicsRules.Valid(Gun("blunt")));
    }
}
