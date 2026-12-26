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
        // Quebra que não esgota o HP: fica com o que restou (correção ao 3.3), sem HP fixado em 1.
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
        // Golpe todo mitigado não desgasta.
        Assert.Equal(600, Left(Hit(frozen, 0)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(500, 0)]
    [InlineData(0, 7)]
    [InlineData(250_000, 90_000)]
    public void ABreakUnderTrwanieReturnsWithOneHpAndDropsWhateverWasOwed(decimal owed, decimal last)
    {
        var frozen = TrwanieRules.Begin(Active(integrity: 600), "Fixture", 0).Value!;
        // A estrutura chega inteira ao golpe final; só a dívida muda.
        if (owed > 0) { frozen = Hit(frozen, owed, id: "owed"); frozen = frozen with { Resurgence = frozen.Resurgence! with { RemainingIntegrity = 600 } }; }
        var before = JsonSerializer.Serialize(frozen);
        var back = Hit(frozen, last, 40_000, id: "break"); var health = back.Resources!.Health!;
        Assert.Equal((1m, LifeState.Alive, false, 0m, true), (back.CurrentHp!.Value, health.Life, health.Frozen, Left(back), back.Resurgence!.AwaitingAwakening));
        Assert.Null(health.Trwanie); Assert.Empty(health.Parcels!); Assert.Equal((frozen.CurrentEnergy, 0), (back.CurrentEnergy, health.DeathFailures));
        Assert.Equal((Reference - 1, false), (health.UnattributedDeficit, health.RequiresArbitration));
        // A dívida fica só como histórico: valor certo, nada cobrado, e o mesmo impacto não entra outra vez.
        var record = Assert.Single(health.TrwanieSettlements!);
        Assert.Equal((owed + last, 0m, 0m, true), (record.Total, record.Applied, record.Overkill, record.Discarded));
        Assert.True(HealthRules.Validate(back).IsSuccess); Assert.True(SheetRules.Validate(back).IsSuccess, SheetRules.Validate(back).Error);
        Assert.Equal("trwanie_not_active", TrwanieRules.End(back, "late", 10).Error);
        Assert.Equal(before, JsonSerializer.Serialize(frozen));
        // Sem invulnerabilidade: o golpe seguinte vale, e já não há estrutura para salvar ninguém.
        var again = Hit(back, 50, 40_000, id: "after"); Assert.Equal((0m, LifeState.Dying), (again.CurrentHp!.Value, again.Resources!.Health!.Life));
        Assert.Single(again.Resources.Health.TrwanieSettlements!);
    }

    [Fact]
    public void OnlyTheDebtOfThatTrwanieDisappears()
    {
        // Uma ferida paga antes, uma lesão e um Trwanie encerrado no comum continuam como estavam.
        var hurt = Hit(Active(), 10_000, id: "old"); hurt = HealthRules.Apply(hurt, new(HealthAction.RecordInjury, Injury: new("i", "braço", "comprometida")), "injury", 1).Value!;
        var paid = TrwanieRules.End(Hit(TrwanieRules.Begin(hurt, "Primeiro", 2).Value!, 1_000, id: "first"), "end", 3).Value!;
        var back = Hit(Hit(TrwanieRules.Begin(paid, "Segundo", 4).Value!, 5_000, id: "second"), 0, 40_000, id: "break"); var health = back.Resources!.Health!;
        Assert.Equal([10_000m, 1_000m], health.Parcels!.Select(p => p.Remaining)); Assert.Equal("i", Assert.Single(health.Injuries!).Id);
        Assert.Equal([false, true], health.TrwanieSettlements!.Select(t => t.Discarded)); Assert.Equal(5_000, health.TrwanieSettlements![1].Total);
        Assert.Equal((1m, Reference - 1), (back.CurrentHp!.Value, health.UnattributedDeficit + health.Parcels!.Sum(p => p.Remaining)));
        // Trwanie que acaba sem quebra cobra normalmente, e o texto antigo guardado não ganha campo novo.
        Assert.Equal(89_000, paid.CurrentHp); Assert.DoesNotContain("Discarded", JsonSerializer.Serialize(paid));
    }

    [Fact]
    public void ABreakNeverRewritesWhatWasAlreadyRecorded()
    {
        static string[] Text(SheetState sheet) => [.. (sheet.Resources!.Health!.Journal ?? []).Select(fact => JsonSerializer.Serialize(fact))];
        // Caiu num golpe; a estrutura só quebra depois. A queda aconteceu e fica igual, com autor e contagem.
        var fallen = Hit(Active(integrity: 600), 100_000, id: "fall"); var past = Text(fallen);
        Assert.Equal((0m, LifeState.Dying), (fallen.CurrentHp!.Value, fallen.Resources!.Health!.Life)); Assert.Equal(LifeState.Dying, fallen.Resources.Health.Journal![^1].Life);
        var separate = RacialResurgenceRules.DamageIntegrity(fallen, "encounter", 600, time: 7).Value!;
        var structure = Hit(fallen, 0, 40_000, id: "halo"); var body = Hit(fallen, 10, 40_000, id: "both");
        foreach (var back in new[] { separate, structure, body })
        {
            Assert.Equal((1m, LifeState.Alive, true), (back.CurrentHp!.Value, back.Resources!.Health!.Life, back.Resurgence!.AwaitingAwakening));
            Assert.Equal(past, Text(back)[..past.Length]);
            Assert.Equal(("resurgence-break", VitalCause.Resurgence, -1m, LifeState.Alive), (back.Resources.Health.Journal![^1].Id, back.Resources.Health.Journal[^1].Cause, back.Resources.Health.Journal[^1].Change, back.Resources.Health.Journal[^1].Life));
        }
        Assert.Equal(past.Length + 1, Text(separate).Length); Assert.Equal(past.Length + 1, Text(structure).Length); Assert.Equal(past.Length + 2, Text(body).Length);
        // No mesmo golpe a quebra vem antes da queda: só o fato dele muda, e o que já havia continua.
        var hurt = Hit(Active(integrity: 600), 100, id: "old"); past = Text(hurt);
        var same = Hit(hurt, 200_000, 40_000, id: "same"); var facts = same.Resources!.Health!.Journal!;
        Assert.Equal(past, Text(same)[..past.Length]); Assert.Equal(past.Length + 2, facts.Length);
        Assert.Equal(("same", LifeState.Alive, (Guid?)B), (facts[^2].Id, facts[^2].Life, facts[^2].Shares![0].AuthorId));
        // Sem registro anterior também vale.
        Assert.Single(RacialResurgenceRules.DamageIntegrity(Active(hp: 0), "encounter", 600).Value!.Resources!.Health!.Journal!);
    }

    [Fact]
    public void TheHpMissingAfterTheReturnCanBeCuredOnceTheMasterNamesItsOrigin()
    {
        CampaignState Mesa(SheetState sheet) { var s = Setup(); return s with { Encounters = [], Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() }; }
        Result<CampaignState> Change(CampaignState s, HealthCommand health) => ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: health, Reason: "Mestre"));
        CampaignState Done(CampaignState s, HealthCommand health) { var done = Change(s, health); Assert.True(done.IsSuccess, done.Error); return done.Value!; }
        // Trwanie quebrado: falta quase todo o HP e não há ferida. A cura diz o que falta, sem gravar.
        var returned = Mesa(Hit(TrwanieRules.Begin(Active(), "Fixture", 0).Value!, 5_000, 40_000)); var missing = Reference - 1;
        Assert.Equal((1m, missing), (Character(returned, A).CurrentHp!.Value, Character(returned, A).Resources!.Health!.UnattributedDeficit));
        Assert.Equal("healing_deficit_without_origin", Change(returned, new(HealthAction.Heal, 500)).Error);
        // O mestre nomeia só uma parte; a cura alcança essa parte e para nela.
        var part = Done(Done(returned, new(HealthAction.RegisterPriorWound, 300, Origin: "Retorno do Ressurgimento")), new(HealthAction.Heal, 500));
        Assert.Equal((301m, missing - 300), (Character(part, A).CurrentHp!.Value, Character(part, A).Resources!.Health!.UnattributedDeficit));
        // Nomeado o resto, a pessoa volta ao máximo: ninguém fica preso em 1 HP.
        var full = Done(Done(part, new(HealthAction.RegisterPriorWound, missing - 300, Origin: "Retorno do Ressurgimento")), new(HealthAction.Heal, Reference));
        Assert.Equal((Reference, 0m), (Character(full, A).CurrentHp!.Value, Character(full, A).Resources!.Health!.UnattributedDeficit));
        // Se todas as feridas estão registradas, sobra 1 a mais do que falta: o mestre reconcilia e a cura comum segue.
        var fallen = Mesa(Hit(Hit(Active(), 100_000, id: "fall"), 0, 40_000, id: "halo")); var wound = Assert.Single(Character(fallen, A).Resources!.Health!.Parcels!);
        Assert.Equal("ledger_policy_pending", Change(fallen, new(HealthAction.Heal, 500)).Error);
        var healed = Done(Done(fallen, new(HealthAction.ReconcileLedger, ParcelIds: [wound.Id], Allocations: [missing], UnattributedDeficit: 0)), new(HealthAction.Heal, Reference));
        Assert.Equal(Reference, Character(healed, A).CurrentHp);
    }

    [Fact]
    public void AnArbitratedBreakFollowsTheSameReturn()
    {
        SheetState Broken(SheetState sheet) { var broken = RacialResurgenceRules.DamageIntegrity(sheet, "encounter", 600, time: 7); Assert.True(broken.IsSuccess, broken.Error); return broken.Value!; }
        Assert.Equal((Reference, true), (Broken(Active()).CurrentHp!.Value, Broken(Active()).Resurgence!.AwaitingAwakening));
        Assert.Equal(37, Broken(Active(hp: 37)).CurrentHp);
        var frozen = Broken(Hit(TrwanieRules.Begin(Active(), "Fixture", 0).Value!, 5_000)); Assert.Equal((1m, false, 7m), (frozen.CurrentHp!.Value, frozen.Resources!.Health!.Frozen, frozen.Resources.Health.TrwanieSettlements![0].At));
        Assert.Equal((1m, LifeState.Alive), (Broken(Active(hp: 0)).CurrentHp!.Value, Broken(Active(hp: 0)).Resources!.Health!.Life));
        var dead = Active(hp: 0); dead = dead with { Resources = dead.Resources! with { Health = dead.Resources!.Health! with { Life = LifeState.Dead } } };
        Assert.Equal((0m, LifeState.Dead), (Broken(dead).CurrentHp!.Value, Broken(dead).Resources!.Health!.Life));
    }

    // Combate com Trwanie de verdade: custo, maestria e vínculo do encontro. O Ressurgimento é montado à mão, porque a ativação segue bloqueada.
    private static CampaignState InForm(decimal integrity = 600, int rank = 5, RacialEnergyNature nature = RacialEnergyNature.Divine, CombatAttack? attack = null)
    {
        var s = TrwanieLifecycleTests.Ready(rank);
        if (attack is not null) s = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Attacks = [attack] } } : p).ToArray() }] };
        return s with
        {
            MasteryCatalog = [SheetCatalog.Masteries[0] with { Id = TrwanieLifecycleTests.Mastery }],
            Characters = s.Characters.Select(c => c.Id != A ? c : c with
            {
                Sheet = c.Sheet! with
                {
                    ConventionalAscensionActive = false,
                    RacialIdentity = new(RacialOrigin.Hybrid, nature, HybridStage.Acceptance, "fixture"),
                    Resurgence = new(Guid.NewGuid(), Encounter(s).Id, 600, integrity, HpReference: SheetRules.HpMaximum(c.Sheet!))
                }
            }).ToList()
        };
    }

    [Fact]
    public void TheDivineFormMayUseTrwanieAndPaysForItLikeAnyoneElse()
    {
        var s = TrwanieLifecycleTests.Activate(InForm()); Assert.True(Character(s, A).Resources!.Health!.Frozen); Assert.Equal(17_000, Character(s, A).CurrentEnergy);
        Result<CampaignState> Refused(CampaignState state) => CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.ActivateTrwanie, ActorId: A));
        SheetState With(CampaignState state, Func<SheetState, SheetState> change) => change(Character(state, A));
        CampaignState Put(SheetState sheet) { var ready = InForm(); return ready with { Characters = ready.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() }; }
        Assert.Equal("insufficient_energy", Refused(Put(With(InForm(), x => x with { CurrentEnergy = 2_999 }))).Error);
        Assert.Equal("trwanie_racial_access_required", Refused(InForm(nature: RacialEnergyNature.Demonic)).Error);
        var unknown = InForm(); unknown = unknown with { Assets = unknown.Assets! with { Catalog = new(Manifestations: [TrwanieLifecycleTests.Definition with { Access = TrwanieLifecycleTests.Definition.Access with { Known = false } }]) } };
        Assert.Equal("trwanie_definition_unavailable", Refused(unknown).Error);
        // A forma não abre mais nada, e continua sem poder ser ativada no jogo.
        Assert.False(RacialCapabilityRules.Doskonalosc(Character(InForm(), A)));
        Assert.Equal("resurgence_peak_and_bot_required", CombatResurgenceRules.Prepare(Dead(), Encounter(Dead()), new(CombatAction.GrantResurgence, TargetId: A, Reason: "x", ResurgenceHistoryConfirmed: true, ResurgenceIntegrity: 600), Guid.NewGuid()).Error);
        static CampaignState Dead()
        {
            var state = InForm(); return state with
            {
                Characters = state.Characters.Select(c => c.Id != A ? c : c with
                { Sheet = c.Sheet! with { Resurgence = null, CurrentHp = 0, Resources = c.Sheet.Resources! with { Health = c.Sheet.Resources!.Health! with { Life = LifeState.Dead } } } }).ToList()
            };
        }
    }

    [Fact]
    public void ABlowThatBreaksTheHaloUnderTrwanieClosesItOnceInTheRealCombat()
    {
        // O golpe arrancaria o braço: o ferimento estava na dívida e some com ela.
        var s = TrwanieLifecycleTests.Activate(InForm(integrity: 1, attack: Attack(damage: 5_000, bonus: 50)));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); var energy = Character(s, A).CurrentEnergy; var injuries = Character(s, A).Resources!.Health!.Injuries?.Length ?? 0;
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit")); s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
        var sheet = Character(s, A); var held = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A);
        Assert.Equal((1m, LifeState.Alive, false, energy), (sheet.CurrentHp!.Value, sheet.Resources!.Health!.Life, sheet.Resources.Health.Frozen, sheet.CurrentEnergy));
        Assert.Null(held.Trwanie); Assert.Contains(held.Conditions!, c => c.Id == CombatResurgenceRules.AwakeningConditionId);
        Assert.Equal(injuries, sheet.Resources.Health.Injuries?.Length ?? 0); Assert.True(Assert.Single(sheet.Resources.Health.TrwanieSettlements!).Discarded);
        Assert.Single(Encounter(s).Events!, e => e.Kind == "trwanie_ended"); Assert.True(TrwanieCombatRules.Reconcile(s).IsSuccess);
        // Gravar e ler não muda nada, e as rodadas seguintes não cobram manutenção nem dívida.
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        s = Do(s, new(CombatAction.EndTurn, ActorId: B)); s = Do(s, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 5)])); s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal((1m, energy), (Character(s, A).CurrentHp!.Value, Character(s, A).CurrentEnergy)); Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!);
        s = Do(s, new(CombatAction.End)); Assert.Equal(1, Character(s, A).CurrentHp);
    }

    [Fact]
    public void DamageRegisteredByTheMasterAlsoReleasesTheEncounter()
    {
        var s = TrwanieLifecycleTests.Activate(InForm(integrity: .001m));
        var hurt = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.Damage, 100, Origin: "Veneno"), Reason: "x")); Assert.True(hurt.IsSuccess, hurt.Error);
        var after = SurvivalRules.Settle(s, hurt.Value!);
        Assert.Equal(1, Character(after, A).CurrentHp); Assert.Null(Encounter(after).Participants.Single(p => p.Profile.CharacterId == A).Trwanie);
        Assert.Contains(Encounter(Do(after, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 5)]))).Participants.Single(p => p.Profile.CharacterId == A).Conditions!, c => c.Id == CombatResurgenceRules.AwakeningConditionId);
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
        // Já caído, mas vivo: toda quebra que terminaria em 0 HP devolve com 1.
        SheetState Down(int failures) { var s = Active(integrity: 15, hp: 0); return s with { Resources = s.Resources! with { Health = s.Resources!.Health! with { DeathFailures = failures } } }; }
        Assert.Equal((1m, LifeState.Alive), (Hit(Down(2), 10, 40_000).CurrentHp!.Value, Hit(Down(2), 10, 40_000).Resources!.Health!.Life));
        Assert.Equal((1m, LifeState.Alive), (Hit(Down(0), 10, 40_000).CurrentHp!.Value, Hit(Down(0), 10, 40_000).Resources!.Health!.Life));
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
