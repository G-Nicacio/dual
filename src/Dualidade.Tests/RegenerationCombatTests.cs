using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.RegenerationTests;

namespace Dualidade.Tests;

public sealed class RegenerationCombatTests
{
    private static CampaignState Reload(CampaignState s) => JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
    private static CampaignState Respond(CampaignState s, bool accept, decimal hp = 100) => Do(s, new(CombatAction.ResolveRegeneration,
        ActorId: A, RegenerationWindowId: Encounter(s).RegenerationWindow!.Id, RegenerationAccepted: accept,
        Regeneration: accept ? new(hp, (Character(s, A).Resources!.Health!.Parcels ?? []).Where(RegenerationRules.Eligible).Select(p => p.Id).ToArray(), []) : null));
    [Fact]
    public void AutomaticPeriodicCollisionIsIsolatedButLivingHybridWithoutAutomaticIsUnaffected()
    {
        var condition = new ConditionInstance("periodic", "bleed", "Fixture", PeriodicHpFraction: .01m);
        var pure = Do(Ready(), new(CombatAction.AddCondition, TargetId: A, Condition: condition)); var snapshot = JsonSerializer.Serialize(pure);
        Assert.Equal("regeneration_boundary_requires_arbitration", CombatEngine.Apply(pure, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: A)).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(pure));
        var hybrid = Do(Ready(hybrid: true), new(CombatAction.AddCondition, TargetId: A, Condition: condition));
        hybrid = Do(hybrid, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(490, Character(hybrid, A).CurrentHp);
        Assert.Null(Character(hybrid, A).Resources!.Regeneration);
    }
    [Fact]
    public void DeliberateAndAutomaticComplementWithoutDoubleOverloadOrExtraTurnTick()
    {
        var s = Ready(); Assert.True(AssetCatalogRules.ValidManifestation(Definition));
        s = Do(s, new(CombatAction.Regenerate, ActorId: A, Regeneration: new(1000, ["wound"], [])));
        Assert.Equal(600, Character(s, A).CurrentHp); Assert.False(Encounter(s).Turn!.BonusAvailable);
        s = Do(s, new(CombatAction.ExtraTurn, TargetId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(650, Character(s, A).CurrentHp); Assert.True(Encounter(s).Turn!.Extra);
        Assert.Equal(4775, Character(s, A).CurrentEnergy); Assert.Equal(1, Assert.Single(Character(s, A).Resources!.ManifestationOverloads!).Accumulations);
        s = Do(Reload(s), new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(650, Character(s, A).CurrentHp);
        Assert.Equal(2, Character(s, A).Resources!.Regeneration!.Receipts!.Length);
    }
    [Fact]
    public void UnconsciousPositiveHpAutomaticWorksWhileDeadNeverDoes()
    {
        var s = Ready(); s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "Fixture", Remaining: 10)));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(550, Character(s, A).CurrentHp);
        var dead = Ready(hp: 0); dead = dead with { Characters = dead.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Resources = c.Sheet.Resources! with { Health = c.Sheet.Resources.Health! with { Life = LifeState.Dead } } } } : c).ToList() };
        dead = Do(dead, new(CombatAction.EndTurn, ActorId: A)); Assert.Null(Encounter(dead).RegenerationWindow); Assert.Equal(0, Character(dead, A).CurrentHp);
    }
    [Fact]
    public void VitalWindowPersistsBeforeAnySaveAndSuccessPaysOnceWithoutBonusOrAuto()
    {
        var s = Ready(5, 0); var cursor = Encounter(s).RandomCursor;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(cursor, Encounter(s).RandomCursor);
        Assert.NotNull(Encounter(s).RegenerationWindow); Assert.Equal(0, Character(s, A).CurrentHp);
        Assert.True(Encounter(s).Turn!.BonusAvailable); Assert.False(CombatEngine.Validate(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")).IsSuccess);
        s = Respond(Reload(s), true); Assert.Equal(100, Character(s, A).CurrentHp); Assert.Equal(4650, Character(s, A).CurrentEnergy);
        Assert.Null(Encounter(s).RegenerationWindow); Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "death_save" || e.Kind == "regeneration_automatic");
        Assert.Single(Character(s, A).Resources!.Regeneration!.Receipts!); Assert.Empty(Character(s, A).Resources!.Health!.Injuries!);
        Assert.Equal(cursor, Encounter(s).RandomCursor); Assert.Equal(B, Encounter(s).Turn!.CharacterId);
    }
    [Theory]
    [InlineData(false, 5000)]
    [InlineData(true, 100)]
    public void DeclineOrInsufficientVitalEnergyContinuesExactlyOneSave(bool accept, decimal energy)
    {
        var s = Do(SurvivalRulesTests.Survivors(Ready(hp: 0, energy: energy)), new(CombatAction.EndTurn, ActorId: A)); var w = Encounter(s).RegenerationWindow!;
        s = Do(Reload(s), new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: w.Id, RegenerationAccepted: accept,
            Regeneration: accept ? new(100, ["wound"], []) : null, PhysicalRolls: null));
        Assert.Equal(energy, Character(s, A).CurrentEnergy); Assert.Single(Encounter(s).Events!, e => e.Kind == "death_save");
        Assert.Null(Encounter(s).RegenerationWindow);
        Assert.False(CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: w.Id, RegenerationAccepted: false)).IsSuccess);
    }
    [Fact]
    public void ExtraTurnDoesNotOfferVitalWindowAndFrozenArbitrationNeverPays()
    {
        var s = Ready(hp: 0); var e = Encounter(s); s = s with { Encounters = [e with { Turn = e.Turn! with { Extra = true } }] };
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Null(Encounter(s).RegenerationWindow);
        var frozen = Ready(); frozen = frozen with { Characters = frozen.Characters.Select(c => c.Id == A ? c with { Sheet = TrwanieTests.Begin(c.Sheet!) } : c).ToList() };
        Assert.Equal("regeneration_frozen_requires_arbitration", CombatEngine.Apply(frozen, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: A)).Error);
    }
    [Theory]
    [InlineData(600, true)]
    [InlineData(680, false)]
    public void ExpertUsesDeliberateCapAndOnlySavesWhenFinalHpIsPositive(decimal damage, bool offered)
    {
        var s = Ready(4); s = s with
        {
            Encounters = [Encounter(s) with { Turn = new(B), NextIndex = 2,
            Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Attacks = [Attack(damage: damage, bonus: 50) with { Recovery = RecoveryOrigin.Conventional }] } } : p).ToArray() }]
        };
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
        Assert.Equal(offered, Encounter(s).RegenerationWindow is not null);
        if (!offered) { Assert.Equal(LifeState.Dying, Character(s, A).Resources!.Health!.Life); return; }
        Assert.Equal(500, Character(s, A).CurrentHp); var priorEvents = Encounter(s).Events!.Select(e => JsonSerializer.Serialize(e)).ToArray(); var window = Encounter(s).RegenerationWindow!;
        s = Do(Reload(s), new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: window.Id, RegenerationAccepted: true,
            Regeneration: new(180, ["wound", window.ImpactId + ":0"], [])));
        Assert.Equal(priorEvents, Encounter(s).Events!.Take(priorEvents.Length).Select(e => JsonSerializer.Serialize(e)).ToArray());
        Assert.Single(Encounter(s).Events!, e => e.Kind == "regeneration_impact_settled");
        Assert.Equal(80, Character(s, A).CurrentHp); Assert.Equal(4730, Character(s, A).CurrentEnergy);
        Assert.Equal(LifeState.Alive, Character(s, A).Resources!.Health!.Life);
        Assert.Equal(920, Character(s, A).Resources!.Health!.Parcels!.Sum(p => p.Remaining));
        Assert.Equal(1, Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).ReactionsUsed);
        Assert.Equal(1, Assert.Single(Character(s, A).Resources!.Counters!).Value);
    }

    // Golpe letal que fere e, no mesmo impacto, abre a regeneração de rank 4.
    private static CampaignState LethalAnatomic()
    {
        var s = Ready(4); var e = Encounter(s);
        s = s with
        {
            Encounters = [e with { Turn = new(B), NextIndex = 2, Participants = e.Participants.Select(p => p.Profile.CharacterId == B
                ? p with { Profile = p.Profile with { Attacks = [Attack(damage: 600, bonus: 50) with { Recovery = RecoveryOrigin.Conventional, AnatomyCompatible = true }] } }
                : p with { Profile = p.Profile with { AnatomyProtection = true }, Anatomy = [new("torso", "Tronco"), new("left-arm", "Braço")] }).ToArray() }]
        };
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit", RegionId: "torso"));
        return Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
    }
    private static AnatomyRegion Region(CampaignState s, string id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Anatomy!.Single(r => r.Id == id);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LethalAnatomicImpactSettlesHpBeforeAskingAboutTheWound(bool accept)
    {
        var s = LethalAnatomic();
        Assert.NotNull(Encounter(s).RegenerationWindow); Assert.Null(Encounter(s).AnatomyProtections);
        Assert.Equal(0, Region(s, "torso").Severity); Assert.Empty(Character(s, A).Resources!.Health!.Injuries ?? []);
        Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "anatomy_protection_window");

        var w = Encounter(s).RegenerationWindow!;
        s = Do(Reload(s), new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: w.Id, RegenerationAccepted: accept,
            Regeneration: accept ? new(180, ["wound", w.ImpactId + ":0"], []) : null));
        var hp = Character(s, A).CurrentHp; Assert.Equal(accept ? 80 : 0, hp);
        Assert.Null(Encounter(s).RegenerationWindow); Assert.Equal(0, Region(s, "torso").Severity);
        var window = Assert.Single(Encounter(s).AnatomyProtections!); Assert.Equal("torso", window.RegionId);
        var kinds = Encounter(s).Events!.Select(e => e.Kind).ToArray();
        Assert.True(Array.IndexOf(kinds, "regeneration_impact_settled") < Array.IndexOf(kinds, "anatomy_protection_window"));

        s = Do(Reload(s), new(CombatAction.ResolveAnatomyProtection, ActorId: A, RegionId: "left-arm", AnatomyWindowId: window.Id, PhysicalRolls: [new(20, 20)]));
        Assert.Null(Encounter(s).AnatomyProtections); Assert.Equal(hp, Character(s, A).CurrentHp);
        Assert.Single(Character(s, A).Resources!.Health!.Injuries!, i => i.Id.StartsWith("combat:", StringComparison.Ordinal));
        Assert.Single(Encounter(s).Events!, e => e.Kind == "regeneration_impact_settled");
    }

    [Fact]
    public void WhoDiesByDecliningRegenerationKeepsTheWoundAndNeverChooses()
    {
        var s = LethalAnatomic(); var w = Encounter(s).RegenerationWindow!;
        // Mesma liquidação, com a tolerância a falhas já esgotada: recusar é morrer.
        var sheet = Character(s, A); s = s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources.Health! with { DeathFailures = (int)CombatTurns.DeathFailureLimit(sheet, s) } } } } : c).ToList() };
        s = Do(s, new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: w.Id, RegenerationAccepted: false));
        Assert.Equal(LifeState.Dead, Character(s, A).Resources!.Health!.Life); Assert.Null(Encounter(s).AnatomyProtections);
        Assert.True(Region(s, "torso").Severity > 0); Assert.Equal(0, Region(s, "left-arm").Severity);
        Assert.Single(Character(s, A).Resources!.Health!.Injuries!, i => i.Id == "combat:torso");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScoreCountsTheExpertImpactOnceForItsRealAuthor(bool accept)
    {
        var open = LethalAnatomic(); var w = Encounter(open).RegenerationWindow!;
        // A janela aberta ainda não mudou HP: nenhum número adiantado.
        Assert.DoesNotContain(Character(open, A).Resources!.Health!.Journal ?? [], f => f.Id == w.ImpactId);
        open = CombatScoreTests.Scored(Reload(open));
        var done = Do(open, new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: w.Id, RegenerationAccepted: accept,
            Regeneration: accept ? new(180, ["wound", w.ImpactId + ":0"], []) : null));
        var score = Encounter(CombatScoreRules.Commit(open, done)).Score!;
        var damage = Assert.Single(score.Lines, l => l.Category == ScoreCategory.Damage);
        Assert.Equal((B, A), (damage.AuthorId!.Value, damage.TargetId));
        Assert.Equal(accept ? (600m, 0m) : (500m, 100m), (damage.Amount, damage.Overkill));
        if (accept)
        {
            var healed = Assert.Single(score.Lines, l => l.Category == ScoreCategory.Healing);
            Assert.Equal((A, 180m), (healed.AuthorId!.Value, healed.Amount)); Assert.Empty(score.Milestones);
        }
        else
        {
            Assert.DoesNotContain(score.Lines, l => l.Category == ScoreCategory.Healing);
            var down = Assert.Single(score.Milestones); Assert.False(down.Death); Assert.Equal(B, Assert.Single(down.Impact!).AuthorId);
        }
        CombatScoreTests.Closes(open, done, score, A);
    }
}
