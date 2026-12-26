using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Parecer de 26/12/2026, 2.2 a 2.5: o mesmo golpe no corpo, na estrutura, sob Trwanie e na quebra. A ativação segue bloqueada em jogo.
public sealed class ResurgenceImpactTests
{
    private const decimal Reference = 100_000;
    // H0 = 100.000 é fixture aritmética; o HP real da ficha fica em 100.000 para exercitar as barras inteiras.
    private static SheetState Active(decimal integrity = 600, decimal hp = Reference, HybridStage stage = HybridStage.Acceptance)
    {
        var sheet = SheetRules.Create() with { Level = 6, RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, stage, "fixture"), Secrets = new(EnergyStock: 10000) };
        var level = SheetRules.LevelHp(6);
        sheet = sheet with { Attributes = sheet.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? (Reference - level) / 3 : 10, NaturalBudgetCost = 0 }).ToArray() };
        sheet = sheet with { CurrentHp = hp, CurrentEnergy = 100, ConventionalAscensionActive = false };
        return sheet with
        {
            Resurgence = new(Guid.NewGuid(), "encounter", 600, integrity, HpReference: Reference),
            Resources = new(ControlOverride: 1, Policies: [], Health: HealthRules.Initialize(sheet))
        };
    }
    private static DamageResolution Damage(decimal amount) => new(amount, amount, amount, amount, 0, amount, [new(DamageType.Physical, amount, false, false)]);
    private static Result<CombatImpactCandidate> Try(SheetState sheet, decimal body, decimal structure = 0, Guid? author = null, string id = "hit") =>
        CombatImpactRules.ApplyResolved(sheet, Damage(body), id, 1, sources: [new(CharacterId: author ?? B)], receiver: A, structure: structure);
    private static SheetState Hit(SheetState sheet, decimal body, decimal structure = 0, Guid? author = null, string id = "hit")
    {
        var hit = Try(sheet, body, structure, author, id); Assert.True(hit.IsSuccess, hit.Error); return hit.Value!.Sheet;
    }
    private static decimal Left(SheetState sheet) => sheet.Resurgence!.RemainingIntegrity;

    [Fact]
    public void ActivationRecordsThePeaksMaximumAndItNeverMovesAgain()
    {
        var dead = Active() with { Resurgence = null, CurrentHp = 0 }; dead = dead with { Resources = dead.Resources! with { Health = dead.Resources!.Health! with { Life = LifeState.Dead } } };
        var granted = RacialResurgenceRules.Grant(dead, Guid.NewGuid(), "encounter", false, 600).Value!;
        Assert.Equal((Reference, granted.CurrentHp), (granted.Resurgence!.HpReference, granted.Resurgence.HpReference));
        foreach (var change in new[] { -500m, 1_000 })
        {
            // O HP máximo atual muda depois da ativação; o desgaste do mesmo golpe, não.
            var moved = Active(hp: 50_000); moved = moved with { Attributes = moved.Attributes.Select(a => a.Kind == AttributeKind.Constitution ? a with { NaturalValue = a.NaturalValue + change } : a).ToArray() };
            Assert.NotEqual(Reference, SheetRules.HpMaximum(moved)); Assert.Equal(585, Left(Hit(moved, 10_000)));
        }
    }

    [Theory]
    [InlineData(10_000, 0, 585, 90_000)]
    [InlineData(0, 10_000, 450, 100_000)]
    [InlineData(10_000, 10_000, 435, 90_000)]
    [InlineData(0, 40_000, 0, 100_000)]
    [InlineData(0, 0, 600, 100_000)]
    public void BodyAndStructureFromTheSameBlowAddUpOnce(decimal body, decimal structure, decimal integrity, decimal hp)
    {
        var hit = Hit(Active(), body, structure);
        Assert.Equal((integrity, hp, integrity == 0), (Left(hit), hit.CurrentHp!.Value, hit.Resurgence!.AwaitingAwakening));
        // Quebra sem morte: retorno comum, sem HP fixado em 1.
        Assert.Equal(LifeState.Alive, hit.Resources!.Health!.Life);
    }

    [Fact]
    public void OnlyReceivedDamageCountsWhateverItsSource()
    {
        Assert.Equal(600, Left(Hit(Active(), 10_000, author: A)));
        var reflected = CombatImpactRules.ApplyResolved(Active(), Damage(10_000), "reflect", 1, sources: [new(CharacterId: A, ReflectorId: B)], receiver: A).Value!.Sheet;
        Assert.Equal(585, Left(reflected));
        Result<SheetState> Registered(HealthParcelKind kind) => HealthRules.Apply(Active(), new(HealthAction.Damage, 10_000, kind, "Veneno"), "registered", 1);
        Assert.Equal((585m, 600m), (Left(Registered(HealthParcelKind.Conventional).Value!), Left(Registered(HealthParcelKind.VitalCost).Value!)));
        // Cura devolve HP, não integridade.
        var healed = HealthRules.Apply(Hit(Active(), 10_000), new(HealthAction.Heal, 10_000), "heal", 2).Value!;
        Assert.Equal((Reference, 585m), (healed.CurrentHp!.Value, Left(healed)));
        // Golpe acima do HP disponível conta só até ele.
        Assert.Equal(597, Left(Hit(Active(hp: 2_000), 50_000)));
        var many = Active(); for (var i = 0; i < 100; i++) many = Hit(many, 10, id: "hit" + i);
        Assert.Equal((598.5m, 598.5m), (Left(many), Left(Hit(Active(), 1_000))));
    }

    [Fact]
    public void AFullBarLeavesTheStructureStandingAndDeathFollowsItsOwnRules()
    {
        var hit = Hit(Active(), 100_000);
        Assert.Equal((450m, 0m, LifeState.Dying, false), (Left(hit), hit.CurrentHp!.Value, hit.Resources!.Health!.Life, hit.Resurgence!.AwaitingAwakening));
    }

    [Fact]
    public void TrwanieWearsOnReceiptAndThePaymentDoesNotChargeAgain()
    {
        var frozen = TrwanieRules.Begin(Active(), "Fixture", 0).Value!;
        var hit = Hit(frozen, 40_000);
        Assert.Equal((Reference, 540m, true), (hit.CurrentHp!.Value, Left(hit), hit.Resources!.Health!.Frozen));
        // Sem teto pelo HP que ainda não caiu: o adiado conta inteiro.
        Assert.Equal(390, Left(Hit(hit, 100_000, id: "second")));
        var direct = Hit(frozen, 0, 10_000); Assert.Equal((Reference, 450m), (direct.CurrentHp!.Value, Left(direct)));
        var paid = TrwanieRules.End(hit, "end", 10); Assert.True(paid.IsSuccess, paid.Error);
        Assert.Equal((60_000m, 540m), (paid.Value!.CurrentHp!.Value, Left(paid.Value)));
        // Quebra com dívida pendente: ninguém decidiu o destino dela, então nada é aplicado.
        var before = JsonSerializer.Serialize(hit); Assert.Equal("resurgence_break_under_trwanie_requires_decision", Try(hit, 0, 40_000).Error);
        Assert.Equal(before, JsonSerializer.Serialize(hit));
    }

    [Fact]
    public void TheBreakPrevailsOverTheSameBlowsDeathOnlyOnce()
    {
        var saved = Hit(Active(integrity: 15), 200_000, id: "last");
        Assert.Equal((1m, LifeState.Alive, 0m, true), (saved.CurrentHp!.Value, saved.Resources!.Health!.Life, Left(saved), saved.Resurgence!.AwaitingAwakening));
        Assert.Equal((100m, 0), (saved.CurrentEnergy!.Value, saved.Resources.Health.DeathFailures)); Assert.True(HealthRules.Validate(saved).IsSuccess);
        Assert.DoesNotContain(saved.Resources.Health.Journal!, f => f.Life is LifeState.Dying or LifeState.Dead);
        // CD 30: 19 com VON 10 não acorda; 20 com ajuda suficiente acorda, sem curar.
        Assert.True(RacialResurgenceRules.AttemptAwakening(saved, 19).Value!.Resurgence!.AwaitingAwakening);
        var awake = RacialResurgenceRules.AttemptAwakening(saved, 20, assistance: 10).Value!; Assert.Equal((false, 1m), (awake.Resurgence!.AwaitingAwakening, awake.CurrentHp!.Value));
        // O próximo golpe letal já não encontra estrutura nenhuma.
        foreach (var later in new[] { saved, awake }) Assert.Equal((0m, LifeState.Dying), (Hit(later, 50, id: "again").CurrentHp!.Value, Hit(later, 50, id: "again").Resources!.Health!.Life));
        // Letal sem quebra não recebe o 1 HP. Morto antes não volta.
        Assert.Equal(0, Hit(Active(integrity: 151), 200_000).CurrentHp);
        var dead = Active(integrity: 15, hp: 0); dead = dead with { Resources = dead.Resources! with { Health = dead.Resources!.Health! with { Life = LifeState.Dead } } };
        Assert.Equal("dead_no_revival", Try(dead, 10, 40_000).Error);
        // Já caído: o golpe que quebra e completa a morte salva; o que só quebra segue o retorno comum.
        SheetState Down(int failures) { var s = Active(integrity: 15, hp: 0); return s with { Resources = s.Resources! with { Health = s.Resources!.Health! with { DeathFailures = failures } } }; }
        Assert.Equal((1m, LifeState.Alive), (Hit(Down(2), 10, 40_000).CurrentHp!.Value, Hit(Down(2), 10, 40_000).Resources!.Health!.Life));
        Assert.Equal((0m, LifeState.Dying), (Hit(Down(0), 10, 40_000).CurrentHp!.Value, Hit(Down(0), 10, 40_000).Resources!.Health!.Life));
    }

    [Fact]
    public void InCombatACommonNpcIsSavedByTheBreakAndSleepsUntilTheHarderCheck()
    {
        var s = Setup(pa: Profile(A, Attack(damage: 200_000, bonus: 100)));
        CampaignState Against(decimal integrity)
        {
            var target = Active(integrity); target = target with { Resurgence = target.Resurgence! with { EncounterId = Encounter(s).Id } };
            var ready = s with { Characters = s.Characters.Select(c => c.Id == B ? c with { Sheet = target } : c).ToList() };
            return Do(Do(ready, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15)]));
        }
        var broken = Against(15);
        Assert.Equal((1m, LifeState.Alive), (Character(broken, B).CurrentHp!.Value, Character(broken, B).Resources!.Health!.Life));
        Assert.Contains(Encounter(broken).Participants.Single(p => p.Profile.CharacterId == B).Conditions!, c => c.Id == CombatResurgenceRules.AwakeningConditionId);
        broken = Do(Do(broken, new(CombatAction.EndTurn, ActorId: A)), new(CombatAction.EndTurn, ActorId: B, PhysicalRolls: [new(20, 19)]));
        Assert.Single(Encounter(broken).Events!, e => e.Kind == "resurgence_awakening"); Assert.DoesNotContain(Encounter(broken).Events!, e => e.Kind == "death_save");
        var standing = Against(600); Assert.Equal((LifeState.Dead, 450m), (Character(standing, B).Resources!.Health!.Life, Left(Character(standing, B))));
    }
}
