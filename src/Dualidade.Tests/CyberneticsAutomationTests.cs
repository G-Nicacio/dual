using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Domain.CyberPropertyKind;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// O que era do mestre na cibernética e agora sai sozinho: defesa pelo aliado, desgaste por defeito, perks de implante, sorteio com peso e leitura do corpo no índice.
public sealed partial class CyberneticsTests
{
    private static readonly Guid Ally = new("00000000-0000-4000-8000-0000000000ca");

    private static CampaignState Team(string[] hers, string[] his, string? allyTeam = "x", decimal far = 2)
    {
        var state = Table(new(Intruder, Hacks: Know("drain")), new(Intruder, Hacks: Know(hers)));
        state = state with { Characters = [.. state.Characters, new(Ally, "Aliado", "", "", "", true, null, Sheet: Strong())] };
        state = Cy(state, new(CyberAction.InstallSystem, "Fixture", Ally, ModelId: Intruder.Id, ModelVersion: V, Rarity: 4)); state = Cy(state, new(CyberAction.LearnQuickhack, "Fixture", Ally, Quickhacks: Know(his)));
        CombatProfile Of(Guid id, decimal x, string? team) => Profile(id, x: x) with { Team = team, ReactionCapacity = 1 };
        var made = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Ciber", Reason: "Fixture", Profiles: [Of(A, 0, "y"), Of(B, 1, "x"), Of(Ally, far, allyTeam)]), "seed"); Assert.True(made.IsSuccess, made.Error);
        return Do(made.Value!, new(CombatAction.Start, PhysicalRolls: [.. new[] { A, B, Ally }.Order().Select(id => new DiceRoll(20, id == A ? 19 : id == B ? 10 : 1))]));
    }
    [Fact]
    public void Aliado_conectado_barra_a_operacao_gastando_a_propria_reacao()
    {
        var s = Turn(Team([], ["counter"]), "hack:drain", target: B); Assert.Equal((Ally, B), (Encounter(s).Pending!.ReactorId, Encounter(s).Pending!.Plan.TargetId));
        var stopped = Do(s, new(CombatAction.React, ActorId: Ally, CyberId: "hack:counter", PhysicalRolls: D20(20, 1)));
        Assert.Equal((135m, 115m, 1, 0), (Body(stopped, B).Charge, Body(stopped, Ally).Charge, P(stopped, Ally).ReactionsUsed, P(stopped, B).ReactionsUsed)); Assert.Null(Encounter(stopped).Pending);
        var let = Do(s, new(CombatAction.React, ActorId: Ally, PhysicalRolls: D20(20, 1))); Assert.Equal((108m, 135m), (Body(let, B).Charge, Body(let, Ally).Charge)); Assert.Null(Encounter(let).Pending);
        // Quem foi atacado responde primeiro; se deixar passar, a vez é do aliado.
        s = Turn(Team(["counter"], ["counter"]), "hack:drain", target: B); Assert.Equal(B, Encounter(s).Pending!.ReactorId); s = Do(s, new(CombatAction.React, ActorId: B)); Assert.Equal(Ally, Encounter(s).Pending!.ReactorId);
        Assert.Equal(135, Body(Do(s, new(CombatAction.React, ActorId: Ally, CyberId: "hack:counter", PhysicalRolls: D20(20, 1))), B).Charge);
    }
    [Fact]
    public void Aliado_nao_devolve_e_so_defende_a_propria_equipe_ao_alcance()
    {
        // Devolver só serve a quem recebeu; outra equipe, equipe em branco e quem está longe demais não têm janela.
        foreach (var s in new[] { Team([], ["mirror"]), Team([], ["counter"], "z"), Team([], ["counter"], null), Team([], ["counter"], far: 400) })
        { var done = Turn(s, "hack:drain", target: B, rolls: D20(20, 1)); Assert.Null(Encounter(done).Pending); Assert.Equal(108, Body(done, B).Charge); }
    }

    // ---- Desgaste e calor

    private static CampaignState Spoil(CampaignState s, Guid id, CyberDefect defect, string? unit = null)
    {
        s = Cy(s, new(CyberAction.Import, "Fixture", Catalog: new(Defects: [defect]))); var body = Body(s, id);
        return Cy(s, new(CyberAction.AddDefect, "Fixture", id, UnitId: unit ?? body.System.Id, DefectId: defect.Id));
    }
    [Fact]
    public void Defeito_gasta_o_implante_que_segura_o_golpe_e_so_ele()
    {
        var parts = new[] { Part("skin", [Always(PhysicalReduction, .2m)]), Part("eye", [new(SkillBonus, 3, SkillId: "perception")]) };
        var clean = Hit(Clash(Table(new(Plain), new(Plain, Parts: parts)))); Assert.All(Body(clean, B).Implants!, i => Assert.Equal(1600, i.Integrity));
        var s = Hit(Clash(Spoil(Table(new(Plain), new(Plain, Parts: parts)), B, new("frail", V, "frail", "fixture", [new(DefensiveImplantWear, 1)]))));
        Assert.Equal([1600m - CombatValidation.Sheet(s, A).Level, 1600m], Body(s, B).Implants!.Select(i => i.Integrity));
        // Errar não gasta.
        var missed = Hit(Clash(Spoil(Table(new(Plain), new(Plain, Parts: parts)), B, new("frail", V, "frail", "fixture", [new(DefensiveImplantWear, 1)]))), natural: 1); Assert.All(Body(missed, B).Implants!, i => Assert.Equal(1600, i.Integrity));
    }
    [Fact]
    public void Implante_ligado_durante_a_ativacao_do_sistema_gasta_e_a_duracao_maxima_queima()
    {
        var boost = Part("boost", [On(MovementFraction, .5m)], new(CyberCost.Free, 0)); var strain = new CyberDefect("strain", V, "strain", "fixture", [new(ImplantUseWear, .05m, CyberPhase.Active)]);
        var s = Clash(Spoil(Table(new(Double, Parts: [boost]), new()), A, strain)); var cold = Turn(s, Unit(s, A, "boost")); Assert.Equal(1600, Body(cold, A).Implants![0].Integrity);
        var hot = Turn(Turn(s, Sys(s, A)), Unit(s, A, "boost")); Assert.Equal(1520, Body(hot, A).Implants![0].Integrity);
        // Encerrar antes não queima; chegar ao fim, sim.
        var burn = new CyberDefect("heat", V, "heat", "fixture", [new(Overheat, .05m, CyberPhase.AfterFull)]); s = Clash(Spoil(Table(new(Double), new()), A, burn)); var hp = CombatValidation.Sheet(s, A).CurrentHp; s = Turn(s, Sys(s, A));
        Assert.Equal(hp, CombatValidation.Sheet(Do(s, new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A))), A).CurrentHp); s = Round(Round(s)); Assert.Equal(hp - Numbers.Floor(SheetRules.HpMaximum(CombatValidation.Sheet(s, A)) * .05m), CombatValidation.Sheet(s, A).CurrentHp);
    }

    // ---- Perks

    private static PerkDefinition Cyber(string id, PerkEffect effect, decimal value, int rarity = 4) => new(id, V, id, rarity, "Teste", "Implante", "Gatilho", "Efeito", "Limite", "fixture", new([ItemKind.Accessory], Requires: "interface", Cybernetic: true), new(effect, value));
    private static readonly ActivityInterval Calm = new(0, 60, ActivityKind.Meditation);
    private static CampaignState Perked(CampaignState s, params PerkDefinition[] perks) => s with { Assets = new(Catalog: AssetCatalogRules.Import(new(), new([], Perks: perks)).Value) };
    [Fact]
    public void Perk_de_implante_vale_com_a_peca_funcionando_na_raridade_certa()
    {
        var guard = Cyber("fw", PerkEffect.FirmwareGuard, 2); var armed = Plain with { Id = "armed", Perks = [new("fw", V)] };
        var none = new CampaignState(Guid.NewGuid(), "x", 0, [], [], [], [], [], [], [], [], []); CyberChange pack = new(CyberAction.Import, "Fixture", Catalog: new([armed]));
        Assert.Equal("cyber_catalog_perk_unknown", No(none, pack)); Assert.Equal("cyber_catalog_perk_unknown", No(Perked(none, guard with { Fit = new([ItemKind.Accessory]) }), pack)); Assert.Null(No(Perked(none, guard), pack));
        CampaignState Meet(int rarity) { var s = Cy(Perked(Table(new(Intruder, Hacks: Know("drain", "jam")), new()), guard), pack); return Clash(Cy(s, new(CyberAction.InstallSystem, "Fixture", B, ModelId: "armed", ModelVersion: V, Rarity: rarity))); }
        // +10 contra +10 e +2 do perk: dois de vantagem viram empate, e o empate defende.
        Assert.Equal(135, Body(Turn(Meet(4), "hack:drain", target: B, rolls: D20(12, 10)), B).Charge); Assert.Equal(108, Body(Turn(Meet(4), "hack:drain", target: B, rolls: D20(13, 10)), B).Charge);
        var lesser = Meet(3); var before = Body(lesser, B).Charge; Assert.True(Body(Turn(lesser, "hack:drain", target: B, rolls: D20(7, 10)), B).Charge < before);
        Assert.Contains(CyberneticsEngine.Project(Meet(4), true, _ => true)!.Bodies.Single(b => b.CharacterId == B).System.Effects, e => e.StartsWith("fw", StringComparison.Ordinal));
    }
    [Fact]
    public void Suprimir_perks_exige_a_peca_e_cala_so_ela()
    {
        var hush = Hack("hush", 2, [new(QuickhackStepKind.Impose, Rounds: 2, Property: new(PerksSuppressed))]); var mind = Cyber("calm", PerkEffect.MeditationRate, .1m); var chip = Part("chip", []) with { Perks = [new("calm", V)] };
        var s = Perked(Table(new(Intruder), new(Plain)), mind); s = Cy(s, new(CyberAction.Import, "Fixture", Catalog: new([chip], Quickhacks: [hush]))); s = Cy(s, new(CyberAction.LearnQuickhack, "Fixture", A, Quickhacks: Know("hush")));
        s = Clash(Cy(s, new(CyberAction.InstallImplant, "Fixture", B, ModelId: "chip", ModelVersion: V, Rarity: 4))); var unit = Body(s, B).Implants!.Single().Id;
        Assert.Equal("cyber_target_unit_required", Refused(s, "hack:hush", target: B)); Assert.Equal(1.1m, PerkRules.Meditation(s, B, Calm));
        var quiet = Turn(s, "hack:hush", target: B, unit: unit, rolls: D20(20, 1)); Assert.Equal(1, PerkRules.Meditation(quiet, B, Calm)); Assert.True(CyberneticsRules.UnitWorks(quiet, Body(quiet, B), Body(quiet, B).Implants!.Single(), Encounter(quiet)));
    }

    // ---- Sorteio

    [Fact]
    public void Perfil_do_modelo_garante_exclui_e_pesa_sem_mudar_quem_nao_tem_perfil()
    {
        var catalog = new CyberCatalog(Quickhacks: Hacks); QuickhackSlots slots = new(2, 1, 1); string[] Get(string seed, QuickhackLibrary? l) => [.. Quickhacks.Draw(catalog, slots, seed, _ => true, l).Value!.Select(p => p.Id)];
        var library = new QuickhackLibrary([new("drain", 0), new("jam", 20)], ["mirror"]);
        var runs = Enumerable.Range(0, 300).Select(i => Get("s" + i, library)).ToArray();
        Assert.All(runs, r => { Assert.Equal(4, r.Distinct().Count()); Assert.Contains("mirror", r); Assert.DoesNotContain("drain", r); });
        Assert.True(runs.Count(r => r.Contains("jam")) > 270); Assert.InRange(runs.Count(r => r.Contains("scan")), 40, 160); Assert.Equal(runs[7], Get("s7", library));
        Assert.Equal("cyber_quickhack_pool_short", Quickhacks.Draw(catalog, new(1, 0, 0), "x", _ => true, new([.. Hacks.Where(h => h.Tier == 2).Select(h => new QuickhackWeight(h.Id, 0))])).Error);
        Assert.Equal("cyber_quickhack_pool_short", Quickhacks.Draw(catalog, new(1, 0, 0), "x", _ => true, new(Guaranteed: ["nada"])).Error);
        // A cópia do fabricante usa o perfil dele; as outras, o geral.
        var model = Intruder with { Id = "house", Libraries = [new(Guaranteed: ["mirror"]), new(Guaranteed: ["burn"], Manufacturer: "Casa")] };
        Assert.Equal(["burn"], Quickhacks.Library(model, "Casa")!.Guaranteed!); Assert.Equal(["mirror"], Quickhacks.Library(model, null)!.Guaranteed!); Assert.Null(Quickhacks.Library(Intruder, "Casa"));
        var s = Import(Table(new(Plain), new()), model); Assert.Contains(Body(Cy(s, new(CyberAction.InstallSystem, "Fixture", A, ModelId: "house", ModelVersion: V, Rarity: 4, Manufacturer: "Casa")), A).System.Quickhacks!, p => p.Id == "burn");
        foreach (var bad in new[] { model with { Libraries = [new()] }, model with { Libraries = [new(Weights: [new("drain", -1)])] }, model with { Libraries = [new(Guaranteed: ["burn"]), new(Guaranteed: ["down"])] }, model with { Slots = null } })
            Assert.NotNull(No(s, new(CyberAction.Import, "Fixture", Catalog: new([bad with { Version = "2" }]))));
        Assert.DoesNotContain("Libraries", JsonSerializer.Serialize(Intruder)); Assert.DoesNotContain("Perks", JsonSerializer.Serialize(Intruder));
    }

    // ---- Índice e teste

    [Fact]
    public void Indice_conta_o_corpo_modificado_na_parte_dele()
    {
        PowerReference reference = new(1, 1, 10_000); SheetPowerReport Of(CampaignState s, Guid id) => SheetPowerReading.Read(s, CombatValidation.Sheet(s, id), reference, new(), false, CyberneticsRules.Body(s, id)).Value!;
        var s = Table(new(Plain, Parts: [Part("arm", [Always(AttributeFraction, .1m, AttributeKind.Strength)]), Part("legs", [Always(MovementFraction, .5m)]), Part("skin", [Always(DefenseBonus, 3)])]), new());
        // Corpo comum: com atributo altíssimo só o 20 natural acerta, e defesa a mais não teria o que mostrar.
        s = s with { Characters = [.. s.Characters.Select(c => c with { Sheet = c.Sheet! with { Attributes = [.. c.Sheet.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Strength ? 400 : 10 })] } })] }; s = CyberneticsRules.Settle(s, s);
        var (body, bare) = (Of(s, A), Of(s, B)); SheetPowerDimension At(SheetPowerReport r, OptimizationMeasure m) => r.Dimensions.Single(d => d.Measure == m);
        Assert.All(body.Dimensions, d => { Assert.Equal(d.Index, d.Sheet + d.Talents + d.Protection + d.Cybernetics); Assert.Equal(At(bare, d.Measure).Index, d.Sheet); });
        Assert.All(new[] { OptimizationMeasure.Attack, OptimizationMeasure.Movement, OptimizationMeasure.Endurance }, m => Assert.True(At(body, m).Cybernetics > 0)); Assert.Equal(At(bare, OptimizationMeasure.Movement).Value * 1.5m, At(body, OptimizationMeasure.Movement).Value);
        Assert.All(bare.Dimensions, d => Assert.Null(d.Cybernetics)); Assert.DoesNotContain(PowerGap.Cybernetics, body.Gaps);
        // O que precisa ser ligado aparece como não medido.
        Assert.Contains(PowerGap.Cybernetics, Of(Table(new(Double), new()), A).Gaps);
    }
    [Fact]
    public void Implante_soma_na_pericia_e_a_situacao_descrita_espera_confirmacao()
    {
        var s = Table(new(Plain, Parts: [Part("ear", [new(SkillBonus, 2, SkillId: "perception")]), Part("eye", [new(SkillBonus, 3, SkillId: "perception", Text: "detalhe distante")])]), new());
        decimal Total(CampaignState state, bool described) { var r = CheckRules.Apply(state, Guid.NewGuid(), new(CheckKind.Skill, A, "perception", Implants: described), true, "seed"); Assert.True(r.IsSuccess, r.Error); return r.Value!.Checks!.Last().Total; }
        var plain = Total(s with { Cybernetics = null }, false); Assert.Equal((plain + 2, plain + 5), (Total(s, false), Total(s, true)));
    }
}
