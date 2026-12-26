using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatScoreTests
{
    // HP antes menos depois = dano efetivo + custo vital - cura, com ajuste, máximo e retorno em linhas próprias.
    internal static void Closes(CampaignState before, CampaignState after, CombatScore score, Guid id)
    {
        decimal Sum(ScoreCategory category) => score.Lines.Where(l => l.TargetId == id && l.Category == category).Sum(l => l.Amount);
        Assert.Equal(Character(before, id).CurrentHp - Character(after, id).CurrentHp, Sum(ScoreCategory.Damage) + Sum(ScoreCategory.VitalCost) - Sum(ScoreCategory.Healing)
            + Sum(ScoreCategory.DeathSave) + Sum(ScoreCategory.Adjustment) + Sum(ScoreCategory.Maximum) + Sum(ScoreCategory.Resurgence));
        Assert.Equal(0, Sum(ScoreCategory.Unexplained)); Assert.False(score.Incomplete);
    }
    private static CampaignState Sheet(CampaignState s, Guid id, SheetState sheet) => s with { Characters = s.Characters.Select(c => c.Id == id ? c with { Sheet = sheet } : c).ToList() };
    internal static CampaignState Scored(CampaignState s) => s with { Encounters = [Encounter(s) with { Score = new([], []) }] };
    private static CampaignState Health(CampaignState s, Guid id, HealthCommand command)
    {
        var r = ResourceEngine.Apply(s, Guid.NewGuid(), id, new(ResourceAction.Health, Health: command, Reason: "Fixture"));
        Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }

    [Fact]
    public void AN01_EachStageKeepsWhatItRemoved()
    {
        var damage = CombatMath.Damage([new(DamageType.Physical, 1000)], [], [new("armor:a", "Fixture", .25m), new("hart", "Fixture", .4m)], 1000).Value!;
        Assert.Equal([250m, 300m], damage.Stages!.Select(s => s.Amount)); Assert.Equal((550m, 450m), (damage.Prevented, damage.Final));
        // Meio bloqueio, limiar e resistência ficam cada um na sua etapa.
        damage = CombatMath.Damage([new(DamageType.Physical, 100)], [new(DamageType.Physical, Resistant: true)], [new("floor", "Fixture", NullBelowAmount: 30)], 1000, halfBlock: true).Value!;
        Assert.Equal([(PreventionKind.Resistance, 50m), (PreventionKind.Block, 25m), (PreventionKind.Mitigation, 25m)], damage.Stages!.Select(s => (s.Kind, s.Amount)));
        Assert.Equal(0, damage.Final);
    }
    [Fact]
    public void VulnerabilityNeverDiscountsTheDefenseOfAnotherStage()
    {
        var damage = CombatMath.Damage([new(DamageType.Physical, 100)], [new(DamageType.Physical, Vulnerable: true)], [new("armor:a", "Fixture", .5m)], 1000).Value!;
        Assert.Equal(75, damage.Final); Assert.Equal((PreventionKind.Mitigation, 75m), (Assert.Single(damage.Stages!).Kind, damage.Stages![0].Amount));
        Assert.Null(CombatMath.Damage([new(DamageType.Physical, 100)], [new(DamageType.Physical, Vulnerable: true)], [], 1000).Value!.Stages);
    }
    [Fact]
    public void AN05_TrwanieSplitsOneLossAmongItsOriginsOnlyWhenItSettles()
    {
        var other = Guid.NewGuid(); var s = Scored(Setup()); s = Sheet(s, A, TrwanieTests.Begin(TrwanieTests.Wounded(300)));
        CampaignState Hit(CampaignState at, decimal amount, string id, Guid author)
        {
            var hit = CombatImpactRules.ApplyResolved(Character(at, A), CombatMath.Damage([new(DamageType.Physical, amount)], [], [], 1000).Value!, id, 1, sources: [new(CharacterId: author)]);
            Assert.True(hit.IsSuccess, hit.Error); return CombatScoreRules.Commit(at, Sheet(at, A, hit.Value!.Sheet));
        }
        s = Hit(s, 400, "one", B); s = Hit(s, 200, "two", other); s = Hit(s, 150, "three", B);
        Assert.Empty(Encounter(s).Score!.Lines); Assert.Empty(Encounter(s).Score!.Milestones);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        var ended = Sheet(s, A, TrwanieTests.End(Character(s, A))); var shares = Assert.Single(Character(ended, A).Resources!.Health!.Journal!).Shares!;
        Assert.Equal([(160m, 240m), (80m, 120m), (60m, 90m)], shares.Select(x => (x.Effective, x.Overkill)));
        var score = Encounter(CombatScoreRules.Commit(s, ended)).Score!;
        Assert.Equal([(B, 220m, 330m), (other, 80m, 120m)], score.Lines.Select(l => (l.AuthorId!.Value, l.Amount, l.Overkill)));
        // Uma queda, com as três origens guardadas e nenhum vencedor escolhido.
        var down = Assert.Single(score.Milestones); Assert.False(down.Death); Assert.Equal(3, down.Impact!.Length);
        Closes(s, ended, score, A);
    }
    [Fact]
    public void MaximumChangeAdjustmentCostAndUnknownNeverBecomeSomeonesContribution()
    {
        var s = Scored(Setup(a: TrwanieTests.Wounded(600)));
        var cursed = Sheet(s, A, TrwanieTests.Curse(Character(s, A), layer: ModifierLayer.Temporary)); var lost = 600 - Character(cursed, A).CurrentHp!.Value;
        Assert.True(lost > 0); var score = Encounter(CombatScoreRules.Commit(s, cursed)).Score!;
        var line = Assert.Single(score.Lines); Assert.Equal((ScoreCategory.Maximum, lost), (line.Category, line.Amount)); Assert.Null(line.AuthorId); Closes(s, cursed, score, A);
        // A origem da redução fica guardada; quem a aplicou não é inferido nem premiado.
        Assert.Equal("modifier:curse", line.Detail);
        // Congelado, o máximo muda e o HP não: nada a registrar.
        var frozen = Sheet(s, A, TrwanieTests.Begin(Character(s, A))); var after = Sheet(frozen, A, TrwanieTests.Curse(Character(frozen, A), layer: ModifierLayer.Temporary));
        Assert.Empty(Encounter(CombatScoreRules.Commit(frozen, after)).Score!.Lines);

        var paid = Health(s, A, new(HealthAction.Damage, 50, HealthParcelKind.VitalCost, "Sacrifício")); score = Encounter(CombatScoreRules.Commit(s, paid)).Score!;
        line = Assert.Single(score.Lines); Assert.Equal((ScoreCategory.VitalCost, 50m, A), (line.Category, line.Amount, line.AuthorId!.Value)); Closes(s, paid, score, A);

        // Dano arbitrado sem autor conta como dano sem autoria, não como dano do alvo nem do último atacante.
        var arbitrated = Health(s, A, new(HealthAction.Damage, 30, Origin: "Arbitragem")); line = Assert.Single(Encounter(CombatScoreRules.Commit(s, arbitrated)).Score!.Lines);
        Assert.Equal((ScoreCategory.Damage, 30m), (line.Category, line.Amount)); Assert.Null(line.AuthorId);

        var dead = Health(s, A, new(HealthAction.MarkDead, Origin: "Mestre")); score = Encounter(CombatScoreRules.Commit(s, dead)).Score!;
        Assert.Equal(ScoreCategory.Adjustment, Assert.Single(score.Lines).Category); Assert.Equal([false, true], score.Milestones.Select(m => m.Death)); Closes(s, dead, score, A);

        // HP alterado sem fato: aparece como inexplicado e o placar se declara incompleto.
        var tampered = Sheet(s, A, Character(s, A) with { CurrentHp = 590 }); score = Encounter(CombatScoreRules.Commit(s, tampered)).Score!;
        line = Assert.Single(score.Lines); Assert.Equal((ScoreCategory.Unexplained, 10m), (line.Category, line.Amount)); Assert.Null(line.AuthorId); Assert.True(score.Incomplete);
    }
    [Fact]
    public void ReturnFromDeathSaveIsNotHealingAndFactsNeverLeaveTheCommand()
    {
        var s = SurvivalRulesTests.Survivors(Setup()); s = Scored(Health(s, A, new(HealthAction.Damage, Character(s, A).CurrentHp!.Value, Origin: "Fixture")));
        s = CombatScoreRules.Clear(s); var back = Do(s, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.Equal(1, Character(back, A).CurrentHp); Assert.NotEmpty(Character(back, A).Resources!.Health!.Journal!);
        Assert.DoesNotContain("Journal", JsonSerializer.Serialize(back));
        var saved = CombatScoreRules.Commit(s, back); Assert.All(saved.Characters, c => Assert.Null(c.Sheet!.Resources!.Health!.Journal));
        var line = Assert.Single(Encounter(saved).Score!.Lines); Assert.Equal((ScoreCategory.DeathSave, -1m), (line.Category, line.Amount));
        Closes(s, back, Encounter(saved).Score!, A);
        // Encontro encerrado não recebe mais nada.
        var ended = saved with { Encounters = [Encounter(saved) with { Ended = true }] };
        Assert.Same(Encounter(ended).Score, Encounter(CombatScoreRules.Commit(ended, Health(ended, A, new(HealthAction.Damage, 1, Origin: "Depois")))).Score);
    }
    // Três pessoas: B derruba C, A bate no moribundo. O HP fica em 0 o tempo todo.
    private static readonly Guid C = Guid.Parse("00000000-0000-4000-8000-000000000033");
    private static CampaignState Downed(int failures, MitigationPolicy[]? mitigation = null)
    {
        var s = Setup(pa: Profile(A, Attack(damage: 40, bonus: 100)), pb: Profile(B, Attack(damage: 9999, bonus: 100), x: 1)); var e = Encounter(s);
        s = s with
        {
            Characters = [.. s.Characters, s.Characters.Single(c => c.Id == B) with { Id = C, Name = "C" }],
            Encounters = [e with { Score = new([], []), Order = [B, A, C], NextIndex = 1, Turn = new(B), Participants = [.. e.Participants,
                e.Participants.Single(p => p.Profile.CharacterId == B) with { Profile = Profile(C, x: .5m) with { Mitigations = mitigation, ReactionCapacity = 0 } }] }]
        };
        var down = Strike(SurvivalRulesTests.Survivors(s), B); Assert.Equal(LifeState.Dying, Character(down, C).Resources!.Health!.Life);
        var sheet = Character(down, C); down = Sheet(down, C, sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { DeathFailures = failures } } });
        return down with { Encounters = [Encounter(down) with { Turn = new(A), NextIndex = 2 }] };
    }
    private static CampaignState Strike(CampaignState s, Guid actor)
    {
        var next = Do(s, new(CombatAction.Attack, ActorId: actor, TargetId: C, AttackId: "hit", PhysicalRolls: [new(20, 15)]));
        if (Encounter(next).Pending is not null) next = Do(next, new(CombatAction.React, ActorId: C, PhysicalRolls: [new(20, 15)]));
        return JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(CombatScoreRules.Commit(s, next)))!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HitOnSomeoneAlreadyAtZeroKeepsItsAuthorExcessAndCauseOfDeath(bool fatal)
    {
        var limit = (int)CombatTurns.DeathFailureLimit(CombatEngineTests.Sheet());
        var s = Downed(fatal ? limit - 1 : 0); var before = Encounter(s).Score!; var down = Assert.Single(before.Milestones);
        Assert.Equal((false, B), (down.Death, Assert.Single(down.Impact!).AuthorId!.Value));
        var after = Strike(s, A); var score = Encounter(after).Score!;
        Assert.Equal(0, Character(after, C).CurrentHp); Assert.Equal(fatal ? LifeState.Dead : LifeState.Dying, Character(after, C).Resources!.Health!.Life);
        // O golpe existe, é todo excesso e não inventa dano efetivo.
        var hit = Assert.Single(score.Lines, l => l.Category == ScoreCategory.Damage && l.AuthorId == A); Assert.Equal((0m, 40m), (hit.Amount, hit.Overkill));
        Assert.Equal(before.Lines.Where(l => l.AuthorId == B).ToArray(), score.Lines.Where(l => l.AuthorId == B).ToArray());
        if (!fatal) { Assert.Equal(JsonSerializer.Serialize(before.Milestones), JsonSerializer.Serialize(score.Milestones)); return; }
        // Quem executa responde pela morte; quem derrubou continua só com a queda.
        Assert.Equal([false, true], score.Milestones.Select(m => m.Death)); var death = score.Milestones[1];
        Assert.Equal(VitalCause.Damage, death.Cause); Assert.Equal(new VitalShare(A, 0, 40), Assert.Single(death.Impact!));
    }
    [Fact]
    public void DefenseOnSomeoneAtZeroKeepsWhoStruckWithoutBecomingCredit()
    {
        ScoreLine[] Prevention(CampaignState s) => Encounter(s).Score!.Lines.Where(l => l.Category == ScoreCategory.Prevention && l.AgainstId == A).ToArray();
        var s = Strike(Downed(0, [new("armor:a", "Fixture", .25m)]), A);
        var stage = Assert.Single(Prevention(s)); Assert.Equal((10m, C, PreventionKind.Mitigation, "armor:a"), (stage.Amount, stage.AuthorId!.Value, stage.Stage!.Value, stage.Detail));
        Assert.Equal((0m, 30m), Encounter(s).Score!.Lines.Where(l => l.Category == ScoreCategory.Damage && l.AuthorId == A).Select(l => (l.Amount, l.Overkill)).Single());
        // Defesa total: nenhuma falha de morte, nenhum dano, mas a etapa fica com o atacante.
        var before = Downed(0, [new("floor", "Fixture", NullBelowAmount: 100)]); s = Strike(before, A);
        Assert.Equal(40, Assert.Single(Prevention(s)).Amount); Assert.Equal(0, Character(s, C).Resources!.Health!.DeathFailures);
        Assert.DoesNotContain(Encounter(s).Score!.Lines, l => l.Category == ScoreCategory.Damage && l.AuthorId == A);
        Assert.Equal(JsonSerializer.Serialize(Encounter(before).Score!.Milestones), JsonSerializer.Serialize(Encounter(s).Score!.Milestones));
    }
    [Fact]
    public void PreventionKeepsFrozenContextReflectionAndNeverGuessesTheAttacker()
    {
        var other = Guid.NewGuid(); var s = Scored(Setup());
        ScoreLine[] Hit(CampaignState at, params DamageComponentSource?[]? sources)
        {
            var damage = CombatMath.Damage((sources ?? [null]).Select(_ => new DamageComponent(DamageType.Physical, 100)).ToArray(), [], [new("armor:a", "Fixture", .5m)], 1000).Value!;
            var hit = CombatImpactRules.ApplyResolved(Character(at, A), damage, "hit", 1, sources: sources); Assert.True(hit.IsSuccess, hit.Error);
            return Encounter(CombatScoreRules.Commit(at, Sheet(at, A, hit.Value!.Sheet))).Score!.Lines.Where(l => l.Category == ScoreCategory.Prevention).ToArray();
        }
        var open = Assert.Single(Hit(s, new DamageComponentSource(CharacterId: B))); Assert.Equal((B, false), (open.AgainstId!.Value, open.Frozen));
        var frozen = Assert.Single(Hit(Sheet(s, A, TrwanieTests.Begin(Character(s, A))), new DamageComponentSource(CharacterId: B)));
        Assert.Equal((B, true, 50m), (frozen.AgainstId!.Value, frozen.Frozen, frozen.Amount));
        var reflected = Assert.Single(Hit(s, new DamageComponentSource(CharacterId: B, ReflectorId: other))); Assert.Equal((other, B), (reflected.AgainstId!.Value, reflected.OriginatorId!.Value));
        Assert.Null(Assert.Single(Hit(s, null)).AgainstId);
        Assert.Null(Assert.Single(Hit(s, new DamageComponentSource(CharacterId: B), new DamageComponentSource(CharacterId: other))).AgainstId);
    }
    [Fact]
    public void DeathAtZeroWithoutABlowKeepsItsOwnCause()
    {
        var s = Downed((int)CombatTurns.DeathFailureLimit(CombatEngineTests.Sheet()) - 1);
        var marked = Encounter(CombatScoreRules.Commit(s, Health(s, C, new(HealthAction.MarkDead, Origin: "Mestre")))).Score!.Milestones[^1];
        Assert.Equal((true, VitalCause.Adjustment), (marked.Death, marked.Cause!.Value)); Assert.Null(marked.Impact);
        s = s with { Encounters = [Encounter(s) with { Turn = new(C), NextIndex = 0 }] };
        var failed = Encounter(CombatScoreRules.Commit(s, Do(s, new(CombatAction.EndTurn, ActorId: C, PhysicalRolls: [new(20, 5)])))).Score!;
        var death = failed.Milestones[^1]; Assert.Equal((true, VitalCause.DeathSave), (death.Death, death.Cause!.Value)); Assert.Null(death.Impact);
        // Quem derrubou segue registrado na queda e no dano acumulado; ninguém é declarado autor da morte.
        Assert.Equal(B, Assert.Single(death.DamageSoFar!).AuthorId); Assert.DoesNotContain(failed.Lines, l => l.Category == ScoreCategory.DeathSave);
    }
}
