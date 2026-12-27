using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Domain.CyberPropertyKind;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Modelos sintéticos: nenhum nome ou número do catálogo da campanha aparece aqui.
public sealed partial class CyberneticsTests
{
    private const string V = "test-1";
    private static CyberProperty On(CyberPropertyKind kind, decimal value = 0, AttributeKind? attribute = null, decimal? cap = null, bool grow = false) => new(kind, value, CyberPhase.Active, attribute, cap, Amplifiable: grow);
    private static CyberProperty Always(CyberPropertyKind kind, decimal value = 0, AttributeKind? attribute = null, decimal? cap = null, bool grow = false, bool matter = false) => new(kind, value, CyberPhase.Passive, attribute, cap, Amplifiable: grow, Structural: matter);
    private static CyberModel So(string id, CyberArchitecture kind, CyberProperty[] properties, CyberActivation? activation = null, QuickhackSlots? slots = null, bool mind = false) =>
        new(id, V, id, CyberKind.OperatingSystem, "fixture", [0, 1, 2, 3, 4], 100, 1000, properties, true, kind, 100, Activation: activation, Slots: slots, Mind: mind);
    private static CyberModel Part(string id, CyberProperty[] properties, CyberActivation? activation = null, decimal space = 20, string? place = null, CyberWeapon? weapon = null) =>
        new(id, V, id, CyberKind.Implant, "fixture", [0, 1, 2, 3, 4], space, 1000, properties, true, Activation: activation, Weapon: weapon, Occupies: place is null ? null : [place]);
    private static CyberActivation Hold(decimal charge = 40, decimal keep = 30, int rounds = 2, int cooldown = 2, CyberCost cost = CyberCost.Bonus) => new(cost, charge, keep, rounds, cooldown);
    private static QuickhackModel Hack(string id, int tier, QuickhackStep[] steps, decimal charge = 10, CyberCost cost = CyberCost.Main, bool offensive = true, int cooldown = 1, bool restricted = false) =>
        new(id, V, id, tier, charge, cost, offensive, steps, "fixture", cooldown, "Texto", Verified: true, Restricted: restricted);
    private static readonly QuickhackModel[] Hacks =
    [
        Hack("drain", 2, [new(QuickhackStepKind.DrainCharge, .2m)]), Hack("block", 2, [new(QuickhackStepKind.DisableImplant, Rounds: 1)]), Hack("jam", 2, [new(QuickhackStepKind.Impose, Rounds: 1, Property: new(Accuracy, -5))]),
        Hack("wall", 2, [new(QuickhackStepKind.Fortify, Rounds: 2, Property: new(DigitalDefense, 5))], cost: CyberCost.Bonus, offensive: false), Hack("scan", 2, [new(QuickhackStepKind.Reveal)], cost: CyberCost.Bonus),
        Hack("counter", 3, [new(QuickhackStepKind.Counter)], 20, CyberCost.Reaction, false, 2), Hack("short", 3, [new(QuickhackStepKind.WearImplant, .25m)], 20), Hack("reset", 3, [new(QuickhackStepKind.EndSustained)], 25),
        Hack("down", 4, [new(QuickhackStepKind.EndSustained), new(QuickhackStepKind.DisableSystem, Rounds: 2)], 50), Hack("mirror", 4, [new(QuickhackStepKind.Reflect)], 45, CyberCost.Reaction, false),
        Hack("net", 4, [new(QuickhackStepKind.Spread, 5)], 55), Hack("burn", 4, [new(QuickhackStepKind.HostDamage, .2m)], 45), Hack("lethal", 4, [new(QuickhackStepKind.HostDamage, .5m, Will: true)], 80, restricted: true)
    ];
    private static readonly CyberDefect[] Defects =
    [
        new("leak", V, "leak", "fixture", [new(SystemCost, .25m)]), new("tired", V, "tired", "fixture", [new(MovementFraction, -.5m, CyberPhase.AfterEnd)]), new("crash", V, "crash", "fixture", [new(Incapacitated, 0, CyberPhase.AfterFull)]),
        new("narrow", V, "narrow", "fixture", [new(IntegrationCost, .2m)])
    ];
    private static readonly CyberModel Plain = So("plain", CyberArchitecture.Neutral, []);
    private static readonly CyberModel Double = So("double", CyberArchitecture.Acceleration, [On(MainActions, 1), On(BonusActions, 1), On(MovementActions, 1), On(Reactions, 1)], Hold());

    private sealed record Rig(CyberModel? System = null, int Rarity = 4, CyberModel[]? Parts = null, int Rank = 0, DefinitionPin[]? Hacks = null, string[]? Defects = null, CyberMind? Mind = null, string? Family = null);
    private static CampaignState Import(CampaignState s, params CyberModel[] models) => Cy(s, new(CyberAction.Import, "Fixture", Catalog: new([.. models.DistinctBy(m => m.Id)], Defects, Hacks)));
    private static CampaignState Cy(CampaignState s, CyberChange c) { var r = CyberneticsEngine.Apply(s, Guid.NewGuid(), c); Assert.True(r.IsSuccess, r.Error); return CyberneticsRules.Settle(r.Value!, r.Value!); }
    private static string? No(CampaignState s, CyberChange c) => CyberneticsEngine.Apply(s, Guid.NewGuid(), c).Error;
    private static CyberBody Body(CampaignState s, Guid id) => CyberneticsRules.Body(s, id)!;
    private static CampaignState Table(Rig a, Rig b)
    {
        var state = new CampaignState(Guid.NewGuid(), "Ciber", 0, [], [.. new[] { (A, a), (B, b) }.Select(p => new CharacterRecord(p.Item1, "Ficha", "", "", "", true, null, Sheet: Strong() with
        { Masteries = [.. p.Item2.Rank == 0 ? Array.Empty<MasteryProgress>() : [new("operating-systems", p.Item2.Rank, 0)], .. p.Item2.Family is { } f ? new MasteryProgress[] { new(f, 3, 0) } : []] }))], [], [], [], [], [], [], [], Timeline: new());
        state = Import(state, [.. new[] { a, b }.SelectMany(r => (CyberModel[])[.. r.System is null ? [] : new[] { r.System }, .. r.Parts ?? []]), Plain]);
        foreach (var (id, rig) in new[] { (A, a), (B, b) })
        {
            if (rig.System is null) continue;
            state = Cy(state, new(CyberAction.InstallSystem, "Fixture", id, ModelId: rig.System.Id, ModelVersion: V, Rarity: rig.Rarity));
            foreach (var part in rig.Parts ?? []) state = Cy(state, new(CyberAction.InstallImplant, "Fixture", id, ModelId: part.Id, ModelVersion: V, Rarity: 4));
            foreach (var defect in rig.Defects ?? []) state = Cy(state, new(CyberAction.AddDefect, "Fixture", id, UnitId: Body(state, id).System.Id, DefectId: defect));
            if (rig.Hacks is not null) state = Cy(state, new(CyberAction.LearnQuickhack, "Fixture", id, Quickhacks: rig.Hacks));
            if (rig.Mind is not null) state = Cy(state, new(CyberAction.SetMind, "Fixture", id, Mind: rig.Mind));
        }
        return state;
    }
    private static SheetState Strong() { var s = Sheet(1000); return s with { Attributes = [.. s.Attributes.Select(a => a.Kind is AttributeKind.Strength or AttributeKind.Speed ? a with { NaturalValue = 1000 } : a)] }; }
    private static CampaignState Clash(CampaignState state, decimal distance = 1, bool aFirst = true, int reactions = 1)
    {
        var made = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Ciber", Reason: "Fixture", Profiles: [Punch(A, 0), Punch(B, distance)]), "seed"); Assert.True(made.IsSuccess, made.Error);
        return Do(made.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, aFirst ? 19 : 1), new(20, aFirst ? 1 : 19)]));
        CombatProfile Punch(Guid id, decimal x) => Profile(id, x: x) with
        {
            ReactionCapacity = reactions,
            Attacks = [new("fist", "Soco", "fixture", V, AttributeKind.Strength, [new(1, 10)], MasteryId: "martial-arts", ReachMetres: 500, Form: PhysicalForm.Blunt), new("jab", "Soco rápido", "fixture", V, AttributeKind.Strength, [new(1, 10)], ReachMetres: 500, Cost: CombatCost.Bonus)],
            ManeuverApprovals = [new(ManeuverKind.Push, id == A ? B : A, "Fixture")],
            Anatomy = [new("head", "Cabeça")]
        };
    }
    private static CampaignState Fight(Rig a, Rig? b = null, decimal distance = 1, bool aFirst = true, int reactions = 1) => Clash(Table(a, b ?? new()), distance, aFirst, reactions);
    private static string Sys(CampaignState s, Guid id) => "unit:" + Body(s, id).System.Id;
    private static string Unit(CampaignState s, Guid id, string model) => "unit:" + Body(s, id).Implants!.Single(i => i.ModelId == model).Id;
    private static CampaignState Turn(CampaignState s, string id, bool energy = false, Guid? target = null, DiceRoll[]? rolls = null, string? unit = null, Guid[]? targets = null, string? inner = null, AttributeKind? attribute = null) =>
        Do(s, new(CombatAction.ActivateCyber, ActorId: Encounter(s).Turn!.CharacterId, CyberId: id, CyberEnergy: energy, TargetId: target, PhysicalRolls: rolls, CyberUnitId: unit, CyberTargets: targets, CyberInnerId: inner, CyberAttribute: attribute));
    private static string? Refused(CampaignState s, CombatChange c) => CombatEngine.Validate(s, c with { EncounterId = Encounter(s).Id }).Error;
    private static string? Refused(CampaignState s, string id, bool energy = false, Guid? target = null, string? unit = null) => Refused(s, new(CombatAction.ActivateCyber, ActorId: Encounter(s).Turn!.CharacterId, CyberId: id, CyberEnergy: energy, TargetId: target, CyberUnitId: unit));
    private static CampaignState Pass(CampaignState s) => Do(s, new(CombatAction.EndTurn, ActorId: Encounter(s).Turn!.CharacterId));
    private static CampaignState Round(CampaignState s) { var r = Encounter(s).Round; while (Encounter(s).Round == r) s = Pass(s); return s; }
    private static CampaignState Hit(CampaignState s, string attack = "fist", int natural = 15, int die = 5, DefenseChoice defense = DefenseChoice.None, string? strike = null, string? answer = null, string? region = null, int dice = 1)
    {
        var who = Encounter(s).Turn!.CharacterId; var whom = who == A ? B : A;
        s = Do(s, new(CombatAction.Attack, ActorId: who, TargetId: whom, AttackId: attack, CyberId: strike, RegionId: region));
        DiceRoll[] rolls = [new(20, natural), .. natural == 1 ? [] : Enumerable.Repeat(new DiceRoll(10, die), dice)];
        if (Encounter(s).Pending is null) return s;
        var react = new CombatChange(CombatAction.React, EncounterId: Encounter(s).Id, ActorId: whom, Defense: defense, CyberId: answer, PhysicalRolls: rolls, Reason: "Fixture");
        // Um ataque que erra não pede dado de dano.
        return CombatEngine.Apply(s, Guid.NewGuid(), react) is { IsSuccess: true } landed ? landed.Value! : Do(s, react with { PhysicalRolls = [rolls[0]] });
    }
    private static CombatEvent Last(CampaignState s, string kind = "attack") => Encounter(s).Events!.Last(e => e.Kind == kind);
    private static decimal Hurt(CampaignState s) => Last(s).Damage!.Final;
    private static Participant P(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id);
    private static decimal Attribute(CampaignState s, Guid id, AttributeKind kind) => SheetRules.Derive(CombatValidation.Sheet(s, id)).Value!.Single(a => a.Kind == kind).Effective;
    private static DiceRoll[] D20(params int[] values) => [.. values.Select(v => new DiceRoll(20, v))];

    // ---- Instalação

    [Fact]
    public void Um_sistema_por_pessoa_e_nenhum_implante_sem_ele()
    {
        var part = Part("arm", [Always(CarryFraction, .5m)]); var s = Import(Table(new(), new()), part);
        Assert.Equal("cyber_system_required", No(s, new(CyberAction.InstallImplant, "x", A, ModelId: "arm", ModelVersion: V)));
        s = Cy(s, new(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: V)); s = Cy(s, new(CyberAction.InstallImplant, "x", A, ModelId: "arm", ModelVersion: V));
        s = Cy(s, new(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: V, Rarity: 4));
        Assert.Single(s.Cybernetics!.Bodies!); Assert.Single(Body(s, A).Implants!);
        Assert.Equal((135m, 135m), (CyberneticsRules.IntegrationMaximum(s, Body(s, A).System), CyberneticsRules.ChargeMaximum(s, Body(s, A))));
        // A troca leva a carga que existia, sem completar.
        Assert.Equal(100, Body(s, A).Charge);
    }
    [Fact]
    public void Origem_pura_e_tecnica_inata_nao_instalam_e_origem_em_aberto_pede_o_mestre()
    {
        var install = new CyberChange(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: V); var s = Table(new(), new());
        CampaignState As(RacialOrigin origin) => s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { RacialIdentity = new(origin, null, null, "Fixture") } } : c)] };
        Assert.Equal("cyber_origin_incompatible", No(As(RacialOrigin.PureDemon), install)); Assert.Equal("cyber_origin_incompatible", No(As(RacialOrigin.PureGoddess), install with { ApproveOrigin = true }));
        Assert.Equal("cyber_origin_requires_gm", No(As(RacialOrigin.Hybrid), install)); Assert.Null(No(As(RacialOrigin.Hybrid), install with { ApproveOrigin = true })); Assert.Null(No(As(RacialOrigin.Human), install));
        var gifted = s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { ManagedAccess = new(true, false) } } : c)] };
        Assert.Equal("cyber_innate_active", No(gifted, install));
    }
    [Fact]
    public void Espaco_do_corpo_e_capacidade_limitam_e_troca_menor_nao_arranca_implante()
    {
        var wide = So("wide", CyberArchitecture.Integration, [Always(IntegrationMultiplier, 3)]); var parts = Enumerable.Range(0, 7).Select(i => Part("p" + i, [], space: 50)).ToArray();
        var s = Import(Table(new(wide, 4, parts), new()), Part("heart-a", [], place: "heart", space: 1), Part("heart-b", [], place: "heart", space: 1), Part("huge", [], space: 60));
        Assert.Equal((350m, 405m), (CyberneticsRules.IntegrationUsed(s, Body(s, A).System, Body(s, A).Implants!), CyberneticsRules.IntegrationMaximum(s, Body(s, A).System)));
        CyberChange Add(string id) => new(CyberAction.InstallImplant, "x", A, ModelId: id, ModelVersion: V);
        Assert.Equal("cyber_capacity_short", No(s, Add("huge"))); s = Cy(s, Add("heart-a")); Assert.Equal("cyber_place_occupied", No(s, Add("heart-b"))); Assert.Equal("cyber_place_occupied", No(s, Add("heart-a")));
        Assert.Equal("cyber_capacity_short", No(s, new(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: V, Rarity: 4))); Assert.Equal(8, Body(s, A).Implants!.Length);
        // Defeito que encarece o espaço também não pode deixar o corpo acima do limite.
        s = Cy(s, Add("huge") with { Action = CyberAction.RemoveImplant, UnitId = Body(s, A).Implants![0].Id }); Assert.Equal(7, Body(s, A).Implants!.Length);
        Assert.Null(No(s, new(CyberAction.AddDefect, "x", A, UnitId: Body(s, A).System.Id, DefectId: "narrow")));
    }
    [Fact]
    public void Revisao_publicada_nao_muda_e_catalogo_invalido_e_recusado()
    {
        var s = Table(new(), new()); Assert.Equal("cyber_revision_immutable", No(s, new(CyberAction.Import, "x", Catalog: new([Plain with { BasePrice = 2 }]))));
        Assert.Null(No(s, new(CyberAction.Import, "x", Catalog: new([Plain])))); Assert.Null(No(s, new(CyberAction.Import, "x", Catalog: new([Plain with { Version = "test-2", BasePrice = 2 }]))));
        Assert.Equal("cyber_catalog_invalid", No(s, new(CyberAction.Import, "x", Catalog: new([Part("skill", [Always(SkillBonus, 1)])]))));
        Assert.Equal("cyber_catalog_reference_unknown", No(s, new(CyberAction.Import, "x", Catalog: new([Part("pulse", [], new(CyberCost.Main, 20, QuickhackId: "missing", Radius: 5))]))));
        Assert.Equal("cyber_model_unknown", No(s, new(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: "outra")));
    }

    // ---- Carga e maestria

    [Theory, InlineData(0, 40), InlineData(1, 38), InlineData(2, 36), InlineData(3, 34), InlineData(4, 32), InlineData(5, 32)]
    public void Maestria_unica_barateia_a_ativacao(int rank, decimal cost)
    {
        var s = Fight(new(Double, Rank: rank)); s = Turn(s, Sys(s, A)); Assert.Equal(135 - cost, Body(s, A).Charge);
    }
    [Fact]
    public void Reducoes_multiplicam_e_a_da_integracao_so_alcanca_implante()
    {
        var single = So("single", CyberArchitecture.Integration, [Always(ImplantCost, -.3m)], Hold(50, 0)); var s = Fight(new(single, Parts: [Part("arm", [On(Accuracy, 1)], Hold(50, 0))], Rank: 5));
        s = Turn(s, Unit(s, A, "arm")); Assert.Equal(135 - 28, Body(s, A).Charge); s = Pass(Pass(s)); s = Turn(s, Sys(s, A)); Assert.Equal(135 - 28 - 40, Body(s, A).Charge);
    }
    [Fact]
    public void So_mestre_paga_com_Energy_respeitando_a_vazao_e_sem_ganhar_carga()
    {
        var s = Fight(new(Double, Rank: 4)); Assert.Equal("cyber_energy_requires_master", Refused(s, Sys(s, A), true));
        s = Fight(new(Double, Rank: 5)); var before = CombatValidation.Sheet(s, A).CurrentEnergy; var limit = EnergyRules.Derive(CombatValidation.Sheet(s, A)).Value!.Limit;
        if (limit < 3200) Assert.Equal("energy_limit_exceeded", Refused(s, Sys(s, A), true));
        s = Cy(Table(new(Double, Rank: 5), new()), new(CyberAction.Configure, "x", Settings: new(EnergyPerCharge: 1))); s = Clash(s);
        s = Turn(s, Sys(s, A), true); Assert.Equal((135m, before - 32), (Body(s, A).Charge, CombatValidation.Sheet(s, A).CurrentEnergy));
        s = Round(s); Assert.Equal((135m, before - 56), (Body(s, A).Charge, CombatValidation.Sheet(s, A).CurrentEnergy));
    }
    [Fact]
    public void Carga_so_volta_fora_de_combate()
    {
        var s = Fight(new(Double)); s = Turn(s, Sys(s, A)); s = Round(s); Assert.Equal(135 - 70, Body(s, A).Charge);
        s = Do(s, new(CombatAction.End, Reason: "Fim")); s = CyberneticsRules.Settle(s, s); Assert.Empty(Body(s, A).Active ?? []);
        var later = s with { Timeline = s.Timeline! with { Seconds = s.Timeline.Seconds + 60 } }; var after = CyberneticsRules.Settle(s, later); Assert.Equal(65 + 13.5m, Body(after, A).Charge);
        after = CyberneticsRules.Settle(s, s with { Timeline = s.Timeline! with { Seconds = s.Timeline.Seconds + 6000 } }); Assert.Equal(135, Body(after, A).Charge);
    }
    [Fact]
    public void Dinamo_rende_no_fim_do_turno_so_sem_nada_sustentado()
    {
        var s = Fight(new(Double, Parts: [Part("dynamo", [Always(ChargePerTurn, 5)])])); s = Turn(s, Sys(s, A)); s = Pass(s); Assert.Equal(95, Body(s, A).Charge);
        s = Pass(s); s = Do(s, new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A))); s = Pass(s); Assert.Equal(70, Body(s, A).Charge);
    }

    // ---- Ações

    [Fact]
    public void Dobro_do_orcamento_num_turno_so_sem_devolver_o_que_ja_foi_gasto()
    {
        var s = Fight(new(Double)); s = Hit(s); s = Turn(s, Sys(s, A)); var turn = Encounter(s).Turn!;
        Assert.Equal((false, false, 1, 1, 1), (turn.MainAvailable, turn.BonusAvailable, turn.ExtraMain, turn.ExtraBonus, turn.ExtraMoves)); Assert.Equal(2, P(s, A).ReactionLimit);
        s = Hit(s); s = Hit(s, "jab"); Assert.Equal("combat_action_unavailable", Refused(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "fist"))); Assert.Equal("combat_action_unavailable", Refused(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "jab")));
        s = Pass(s); Assert.Equal(B, Encounter(s).Turn!.CharacterId); s = Pass(s); turn = Encounter(s).Turn!; Assert.Equal((true, true, 1, 1, 1, 2), (turn.MainAvailable, turn.BonusAvailable, turn.ExtraMain, turn.ExtraBonus, turn.ExtraMoves, Encounter(s).Round));
    }
    [Fact]
    public void Movimento_a_mais_soma_um_deslocamento_inteiro()
    {
        var s = Fight(new(Double)); var normal = CombatMovement.Remaining(s, Encounter(s)); s = Turn(s, Sys(s, A)); Assert.Equal(normal * 2, CombatMovement.Remaining(s, Encounter(s)));
    }
    [Theory, InlineData(true), InlineData(false)]
    public void Duracao_manutencao_e_recarga_contam_rodadas_globais_em_qualquer_iniciativa(bool first)
    {
        var s = Fight(new(Double), aFirst: first); if (!first) s = Pass(s); s = Turn(s, Sys(s, A)); Assert.Equal(95, Body(s, A).Charge); Assert.Equal("cyber_already_active", Refused(s, Sys(s, A)));
        s = Round(s); Assert.Equal((2, 65m), (Encounter(s).Round, Body(s, A).Charge)); Assert.Single(Body(s, A).Active!);
        s = Round(s); Assert.Equal((3, 65m), (Encounter(s).Round, Body(s, A).Charge)); Assert.Empty(Body(s, A).Active ?? []); Assert.Equal(1, P(s, A).ReactionLimit);
        // Usado nas rodadas 1 e 2, recarga nas 3 e 4.
        if (!first) s = Pass(s); Assert.Equal("cyber_cooling_down", Refused(s, Sys(s, A))); s = Round(s); if (!first) s = Pass(s); Assert.Equal("cyber_cooling_down", Refused(s, Sys(s, A))); s = Round(s); if (!first) s = Pass(s); Assert.Null(Refused(s, Sys(s, A)));
    }
    [Fact]
    public void Sem_manutencao_termina_e_encerrar_nao_devolve()
    {
        var s = Table(new(Double), new()); s = Clash(Cy(s, new(CyberAction.SetCharge, "x", A, Amount: 50))); s = Turn(s, Sys(s, A)); s = Round(s); Assert.Empty(Body(s, A).Active ?? []); Assert.Equal(10, Body(s, A).Charge);
        s = Fight(new(Double)); s = Turn(s, Sys(s, A)); s = Do(s, new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A))); Assert.Equal(95, Body(s, A).Charge); Assert.Equal((0, 0), (Encounter(s).Turn!.ExtraMain, Encounter(s).Turn!.ExtraBonus)); Assert.Equal("cyber_cooling_down", Refused(s, Sys(s, A)));
    }

    // ---- Potência e proteção

    [Fact]
    public void Atributo_sobe_com_teto_e_volta_ao_normal_sem_mexer_na_base()
    {
        var torque = So("torque", CyberArchitecture.Overdrive, [On(EffectiveAttributeFraction, .3m, AttributeKind.Strength, 300)], Hold()); var s = Fight(new(torque, Parts: [Part("muscle", [Always(AttributeFraction, .3m, AttributeKind.Strength, 200)])]));
        Assert.Equal(1200, Attribute(s, A, AttributeKind.Strength)); s = Turn(s, Sys(s, A)); Assert.Equal(1500, Attribute(s, A, AttributeKind.Strength)); s = Do(s, new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A)));
        Assert.Equal(1200, Attribute(s, A, AttributeKind.Strength)); Assert.Equal(1000, SheetRules.Derive(CombatValidation.Sheet(s, A)).Value!.Single(a => a.Kind == AttributeKind.Strength).Base);
    }
    [Fact]
    public void Escolha_de_atributo_vale_pela_ativacao()
    {
        var s = Fight(new(Plain, Parts: [Part("flux", [On(AttributeFraction, .15m, cap: 150)], new(CyberCost.Bonus, 10, 0, 3, 1, Choices: [AttributeKind.Strength, AttributeKind.Speed]))]));
        Assert.Equal("cyber_choice_required", Refused(s, Unit(s, A, "flux"))); s = Turn(s, Unit(s, A, "flux"), attribute: AttributeKind.Speed); Assert.Equal((1000m, 1150m), (Attribute(s, A, AttributeKind.Strength), Attribute(s, A, AttributeKind.Speed)));
    }
    [Fact]
    public void Dano_e_protecao_so_mexem_no_fisico_e_cortam_o_que_sobrou()
    {
        var plain = Hurt(Hit(Fight(new(Plain)))); var ruin = So("ruin", CyberArchitecture.Overdrive, [On(PhysicalDamage, .5m)], Hold());
        var s = Fight(new(ruin)); Assert.Equal(plain * 1.5m, Hurt(Hit(Turn(s, Sys(s, A)))));
        Assert.Equal(Math.Floor(plain * .8m * .85m), Hurt(Hit(Fight(new(Plain), new(Plain, Parts: [Part("skin", [Always(PhysicalReduction, .2m)]), Part("bone", [new(PhysicalReduction, .15m, Form: PhysicalForm.Blunt)])])))));
        Assert.Equal(plain, Hurt(Hit(Fight(new(Plain), new(Plain, Parts: [Part("bone", [new(PhysicalReduction, .15m, Form: PhysicalForm.Slashing)])])))));
        var wall = So("wall", CyberArchitecture.Overdrive, [On(PhysicalReduction, 1)], Hold(50, 40, 2, 3, CyberCost.BonusOrReaction)); s = Fight(new(Plain), new(wall));
        s = s with { Encounters = [.. s.Encounters!.Select(e => e with { Participants = [.. e.Participants.Select(p => p with { Profile = p.Profile with { Attacks = [.. p.Profile.Attacks.Select(a => a with { FixedDamage = [new(DamageType.Solar, 7)] })] } })] })] };
        var hp = CombatValidation.Sheet(s, B).CurrentHp; s = Hit(s, answer: Sys(s, B)); Assert.Equal((hp - 7, 1), (CombatValidation.Sheet(s, B).CurrentHp, P(s, B).ReactionsUsed)); Assert.Equal(85, Body(s, B).Charge);
    }
    [Fact]
    public void Resposta_e_defesa_gastam_uma_reacao_cada()
    {
        var wall = So("wall", CyberArchitecture.Overdrive, [On(PhysicalReduction, 1)], Hold(50, 40, 2, 3, CyberCost.BonusOrReaction)); var s = Do(Fight(new(Plain), new(wall)), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "fist"));
        Assert.Equal("combat_reaction_unavailable", Refused(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Dodge, CyberId: Sys(s, B)))); Assert.Null(Refused(s, new(CombatAction.React, ActorId: B, CyberId: Sys(s, B))));
        s = Do(Fight(new(Plain), new(wall), reactions: 2), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "fist")); Assert.Null(Refused(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Dodge, CyberId: Sys(s, B))));
    }
    [Fact]
    public void Critico_garantido_nao_transforma_erro_em_acerto_nem_muda_o_natural()
    {
        var sure = So("sure", CyberArchitecture.Synchrony, [On(GuaranteedCritical), On(Accuracy, 5)], Hold()); var s = Fight(new(sure)); s = Turn(s, Sys(s, A)); var landed = Last(Hit(s, natural: 10)); Assert.Equal((true, true, 10), (landed.Hit, landed.Critical, landed.Natural!.Value));
        var missed = Last(Hit(s, natural: 1)); Assert.Equal((false, false), (missed.Hit, missed.Critical));
    }
    [Fact]
    public void Margem_mira_e_dano_critico()
    {
        var aim = So("aim", CyberArchitecture.Synchrony, [On(CriticalMargin, 5), On(CriticalDamage, .3m), On(AimedRelief, .5m)], Hold()); var bare = Fight(new(Plain)); var s = Fight(new(aim)); s = Turn(s, Sys(s, A));
        Assert.False(Last(Hit(s, natural: 14)).Critical); Assert.True(Last(Hit(s, natural: 15)).Critical); Assert.Equal(Math.Floor(Hurt(Hit(bare)) * 1.5m * 1.3m), Hurt(Hit(s, natural: 15)));
        Assert.Equal(Last(Hit(bare, natural: 10)).AttackTotal - 5, Last(Hit(bare, natural: 10, region: "head")).AttackTotal); Assert.Equal(Last(Hit(s, natural: 10)).AttackTotal - 2.5m, Last(Hit(s, natural: 10, region: "head")).AttackTotal);
    }
    [Fact]
    public void Golpe_reforcado_e_pago_na_tentativa_e_so_vale_desarmado()
    {
        var fist = Part("punch", [On(PhysicalDamage, .5m)], new(CyberCost.Strike, 10)); var s = Fight(new(Plain, Parts: [fist])); var id = Unit(s, A, "punch"); var plain = Hurt(Hit(s));
        Assert.Equal(plain * 1.5m, Hurt(Hit(s, strike: id))); Assert.Equal(125, Body(Hit(s, natural: 1, strike: id), A).Charge); Assert.Equal("cyber_strike_incompatible", Refused(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "jab", CyberId: id))); Assert.Equal("cyber_unavailable", Refused(s, id));
    }

    // ---- Integração

    [Fact]
    public void Integracao_amplia_so_o_marcado_uma_vez_e_o_passivo_dura_fora_da_ativacao()
    {
        var all = So("all", CyberArchitecture.Integration, [Always(IntegrationMultiplier, 3), Always(ImplantCost, -.3m), On(AmplifyPassive, 1), On(AmplifyActive, 1)], Hold(45, 30, 3, 3));
        var s = Fight(new(all, Parts: [Part("muscle", [Always(AttributeFraction, .15m, AttributeKind.Strength, 150, grow: true)]), Part("still", [Always(Accuracy, 2)]), Part("battery", [Always(ChargeMaximum, 25)])]));
        var total = Last(Hit(s)).AttackTotal; Assert.Equal((1150m, 160m), (Attribute(s, A, AttributeKind.Strength), CyberneticsRules.ChargeMaximum(s, Body(s, A)))); s = Turn(s, Sys(s, A));
        Assert.Equal((1300m, 160m), (Attribute(s, A, AttributeKind.Strength), CyberneticsRules.ChargeMaximum(s, Body(s, A)))); Assert.Equal(405, CyberneticsRules.IntegrationMaximum(s, Body(s, A).System));
        Assert.Equal(total + Numbers.AttributeModifier(new(1300)) - Numbers.AttributeModifier(new(1150)), Last(Hit(s)).AttackTotal);
    }

    // ---- Defeitos

    [Fact]
    public void Defeito_cobra_a_mais_e_pesa_depois_de_encerrar()
    {
        var s = Fight(new(Double, Defects: ["leak", "tired"])); var normal = CombatMovement.Maximum(s, Encounter(s), A); s = Turn(s, Sys(s, A)); Assert.Equal(85, Body(s, A).Charge); s = Do(s, new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A)));
        Assert.Equal(normal / 2, CombatMovement.Maximum(s, Encounter(s), A)); s = Round(s); Assert.Equal(normal / 2, CombatMovement.Maximum(s, Encounter(s), A)); s = Round(s); Assert.Equal(normal, CombatMovement.Maximum(s, Encounter(s), A));
    }
    [Fact]
    public void Colapso_so_na_duracao_maxima()
    {
        var s = Fight(new(Double, Defects: ["crash"])); var held = Turn(s, Sys(s, A)); var stopped = Do(held, new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A))); Assert.True(CombatValidation.Cost(Encounter(Round(stopped)).Turn!, P(Round(stopped), A), CombatCost.Main).IsSuccess);
        var full = Round(Round(held)); Assert.Equal("combat_action_unavailable", Refused(full, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "fist"))); full = Round(full); Assert.Null(Refused(full, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "fist")));
    }
    [Fact]
    public void Defeito_oculto_nao_aparece_para_quem_controla()
    {
        var s = Table(new(Double, Defects: ["leak"]), new(Plain)); string[] Seen(bool gm) => CyberneticsEngine.Project(s, gm, id => id == A)!.Bodies.Single(b => b.CharacterId == A).System.Defects;
        Assert.Empty(Seen(false)); Assert.Equal(["leak (oculto)"], Seen(true)); Assert.Null(CyberneticsEngine.Project(s, false, _ => false)); Assert.Null(CyberneticsEngine.Project(s, false, id => id == A)!.Catalog); Assert.Single(CyberneticsEngine.Project(s, false, id => id == A)!.Bodies);
        s = Cy(s, new(CyberAction.RevealDefect, "x", A, UnitId: Body(s, A).System.Id, DefectId: "leak")); Assert.Equal(["leak"], Seen(false));
    }

    // ---- Armas e movimento de implante

    [Fact]
    public void Arma_embutida_vem_do_corpo_com_a_maestria_da_familia()
    {
        var blade = Part("blade", [], weapon: new("long-blades", [new(1, 10)], [AttributeKind.Strength], 2, Form: PhysicalForm.Slashing)); var beam = Part("beam", [], new(CyberCost.Main, 20, Cooldown: 1), weapon: new("eye", [new(2, 10)], [AttributeKind.Precision], 30, false, Type: DamageType.Other));
        var s = Fight(new(Plain, Parts: [blade, beam], Family: "long-blades"), distance: 1.8m); var attacks = P(s, A).Profile.Attacks.Where(a => a.ImplantId is not null).ToArray(); Assert.Equal([4, 2], attacks.Select(a => a.Dice.Single().Count)); Assert.All(attacks, a => Assert.Null(a.WeaponId));
        Assert.True(Last(Hit(s, attacks[0].Id, dice: 4, region: "head")).Hit);
        s = Hit(s, attacks[1].Id, dice: 2, region: "head"); Assert.Equal(115, Body(s, A).Charge); s = Round(s); Assert.Equal("cyber_cooling_down", Refused(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: attacks[1].Id)));
    }
    // Garra implantada soma ao soco e escolhe a forma, como a de vestir. O soco simples continua ali, e a luva não acumula.
    [Fact]
    public void Garra_implantada_soma_ao_golpe_desarmado()
    {
        var claw = Part("claw", []) with { Unarmed = new(Dice: [new(1, 4)], Forms: [PhysicalForm.Slashing, PhysicalForm.Piercing]) };
        var s = Fight(new(Plain, Parts: [claw])); var attacks = P(s, A).Profile.Attacks; var made = attacks.Where(a => a.GearId is not null).ToArray();
        Assert.Equal([PhysicalForm.Slashing, PhysicalForm.Piercing], made.Select(a => a.Form!.Value)); Assert.All(made, a => { Assert.Equal([new DiceTerm(1, 10)], a.Dice); Assert.Null(a.ImplantId); Assert.Equal("martial-arts", a.MasteryId); });
        Assert.Contains(attacks, a => a.Id == "fist" && a.GearId is null);
        var plain = Hurt(Hit(s));
        var open = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: made[0].Id)); var clawed = Hurt(Do(open, new(CombatAction.React, EncounterId: Encounter(open).Id, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 15), new(10, 5), new(4, 3)], Reason: "Fixture"))); Assert.True(clawed > plain);
        // Peça quebrada para de ajudar; o golpe segue como soco.
        var broken = s with { Cybernetics = s.Cybernetics! with { Bodies = [.. s.Cybernetics.Bodies!.Select(b => b.CharacterId == A ? b with { Implants = [.. b.Implants!.Select(i => i with { Integrity = 0 })] } : b)] } }; Assert.Equal(plain, Hurt(Hit(broken, made[0].Id)));
        foreach (var bad in new[] { claw with { Id = "bad", Weapon = new("long-blades", [new(1, 4)], [AttributeKind.Strength], 2) }, claw with { Id = "bad", Unarmed = new(-1) } }) Assert.NotNull(No(s, new(CyberAction.Import, "Fixture", Catalog: new([bad]))));
        Assert.DoesNotContain("Unarmed", System.Text.Json.JsonSerializer.Serialize(Part("plain-part", [])));
    }
    // Garra que para depois de montado o perfil, antes ou depois de declarar o golpe: dano, forma e desgaste são os do soco original.
    [Theory]
    [InlineData("broken", false)]
    [InlineData("broken", true)]
    [InlineData("off", false)]
    [InlineData("off", true)]
    [InlineData("removed", false)]
    [InlineData("removed", true)]
    public void Garra_que_para_devolve_a_forma_original_do_soco(string how, bool declared)
    {
        // O corpo do alvo corta pancada e deixa passar corte: a forma decide a conta.
        var claw = Part("claw", []) with { Unarmed = new(Dice: [new(1, 4)], Forms: [PhysicalForm.Slashing, PhysicalForm.Piercing]) };
        var bone = Part("bone", [new(PhysicalReduction, .5m, CyberPhase.Passive, Form: PhysicalForm.Blunt, Structural: true)]);
        var s = Fight(new(Plain, Parts: [claw]), new(Plain, Parts: [bone])); var fist = P(s, A).Profile.Attacks.Single(a => a.Id == "fist"); Assert.Equal(PhysicalForm.Blunt, fist.Form);
        CampaignState Stop(CampaignState at) => at with
        {
            Cybernetics = at.Cybernetics! with
            {
                Bodies = [.. at.Cybernetics.Bodies!.Select(b => b.CharacterId != A ? b : how switch
        { "removed" => b with { Implants = [] }, "off" => b with { System = b.System with { Integrity = 0 } }, _ => b with { Implants = [.. b.Implants!.Select(i => i with { Integrity = 0 })] } })]
            }
        };
        CampaignState Swing(CampaignState at, string id, bool stop, params DiceRoll[] dice)
        {
            if (stop && !declared) at = Stop(at); at = Do(at, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: id)); if (stop && declared) at = Stop(at);
            return Do(at, new(CombatAction.React, EncounterId: Encounter(at).Id, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 15), .. dice], Reason: "Fixture"));
        }
        var plain = Last(Swing(s, "fist", false, new DiceRoll(10, 5)));
        foreach (var made in P(s, A).Profile.Attacks.Where(a => a.GearId is not null))
        {
            var works = Last(Swing(s, made.Id, false, new(10, 5), new(4, 3))); Assert.Equal(plain.Damage!.Gross / 5 * 8 * 1.35m, works.Damage!.Gross); Assert.True(works.Damage.Final > plain.Damage.Final * 2);
            var stopped = Last(Swing(s, made.Id, true, new DiceRoll(10, 5))); Assert.Equal((plain.Damage.Gross, plain.Damage.Final, plain.AttackTotal), (stopped.Damage!.Gross, stopped.Damage.Final, stopped.AttackTotal));
        }
    }
    // A região descreve; só o lugar declarado pelo modelo exclui. Camadas diferentes do mesmo membro convivem.
    [Fact]
    public void Implantes_da_mesma_regiao_convivem_quando_nao_disputam_o_lugar()
    {
        var bone = Part("bone", [], place: "osso") with { Regions = ["Pernas"] }; var skin = Part("skin", []) with { Regions = ["Pernas"] }; var other = Part("other", [], place: "osso") with { Regions = ["Pernas"] };
        var s = Import(Table(new(Plain, Parts: [bone, skin]), new()), Plain, bone, skin, other); Assert.Equal(2, Body(s, A).Implants!.Length);
        Assert.NotNull(No(s, new(CyberAction.InstallImplant, "x", A, ModelId: "other", ModelVersion: V, Rarity: 4)));
    }
    [Fact]
    public void Desligar_o_sistema_para_a_assistencia_e_deixa_a_materia()
    {
        var s = Table(new(Plain), new(Plain, Parts: [Part("liga", [Always(PhysicalReduction, .4m, matter: true)]), Part("field", [Always(PhysicalReduction, .5m)])])); var with = Hurt(Hit(Clash(s))); s = Cy(s, new(CyberAction.SetIntegrity, "x", B, UnitId: Body(s, B).System.Id, Amount: 0)); var without = Hurt(Hit(Clash(s)));
        var plain = Hurt(Hit(Fight(new(Plain)))); Assert.Equal((Math.Floor(plain * .3m), Math.Floor(plain * .6m)), (with, without));
    }
    [Fact]
    public void Salto_deslocamento_cura_e_ancora()
    {
        var s = Fight(new(Plain, Parts: [Part("leap", [On(LeapMultiplier, 2)], new(CyberCost.Movement, 10)), Part("legs", [Always(MovementFraction, .5m)]), Part("med", [On(HealFraction, .1m)], new(CyberCost.Main, 30, Cooldown: 3))]), new(Plain, Parts: [Part("anchor", [On(ForcedMovementReduction, .5m)], new(CyberCost.Reaction, 15, Cooldown: 1))]));
        var bare = Fight(new(Plain)); Assert.Equal(CombatMovement.Remaining(bare, Encounter(bare)) * 1.5m, CombatMovement.Remaining(s, Encounter(s))); var leap = Turn(s, Unit(s, A, "leap")); Assert.Equal(CombatMovement.Remaining(s, Encounter(s)) * 2, CombatMovement.Remaining(leap, Encounter(leap)));
        var pushed = Do(s, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Push, Destination: new(3))); pushed = Do(pushed, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, CyberId: Unit(s, B, "anchor"), PhysicalRolls: D20(20, 1))); Assert.Equal(2, P(pushed, B).Profile.Position.X); Assert.Equal(1, P(pushed, B).ReactionsUsed);
        Assert.Equal("cyber_nothing_to_heal", Refused(s, Unit(s, A, "med")));
        s = Pass(s); s = Hit(s); s = Pass(s); var hurt = CombatValidation.Sheet(s, A); s = Turn(s, Unit(s, A, "med")); Assert.Equal(Math.Min(SheetRules.HpMaximum(hurt), hurt.CurrentHp!.Value + Math.Floor(SheetRules.HpMaximum(hurt) * .1m)), CombatValidation.Sheet(s, A).CurrentHp);
    }

    // ---- Operações

    private static readonly CyberModel Intruder = So("intruder", CyberArchitecture.Intrusion, [], slots: new(4, 2, 3));
    private static DefinitionPin[] Know(params string[] ids) => [.. ids.Select(i => new DefinitionPin(i, V))];
    [Fact]
    public void Biblioteca_sorteada_uma_vez_sem_repetir_e_acervo_curto_e_recusado()
    {
        var s = Table(new(Intruder), new()); var got = Body(s, A).System.Quickhacks!; Assert.Equal(9, got.Distinct().Count()); Assert.Equal([4, 2, 3], new[] { 2, 3, 4 }.Select(t => got.Count(g => Hacks.Single(h => h.Id == g.Id).Tier == t)));
        Assert.Equal(got, Body(CyberneticsRules.Settle(s, s), A).System.Quickhacks); Assert.Equal(Quickhacks.Draw(s.Cybernetics!.Catalog, new(3, 1, 1), "x", _ => true).Value, Quickhacks.Draw(s.Cybernetics.Catalog, new(3, 1, 1), "x", _ => true).Value);
        Assert.Equal("cyber_quickhack_pool_short", Quickhacks.Draw(s.Cybernetics.Catalog, new(4, 9, 0), "x", _ => true).Error); Assert.Equal("cyber_quickhack_pool_short", Quickhacks.Draw(s.Cybernetics.Catalog, new(1, 0, 0), "x", h => h.Tier > 2).Error);
    }
    [Fact]
    public void Intrusao_exige_interface_alcance_e_perde_no_empate_pagando_do_mesmo_jeito()
    {
        var s = Fight(new(Intruder, Hacks: Know("drain")), new()); Assert.Equal("cyber_target_incompatible", Refused(s, "hack:drain", target: B)); s = Fight(new(Intruder, 2, Hacks: Know("drain")), new(Plain), 31); Assert.Equal("combat_target_out_of_range", Refused(s, "hack:drain", target: B));
        // +10 contra +10: os mesmos dados empatam e a defesa leva.
        s = Fight(new(Intruder, Hacks: Know("drain")), new(Plain)); var tie = Turn(s, "hack:drain", target: B, rolls: D20(10, 10)); Assert.Equal((125m, 135m), (Body(tie, A).Charge, Body(tie, B).Charge)); Assert.False(Last(tie, "quickhack_failed").Hit);
        var energy = CombatValidation.Sheet(s, B).CurrentEnergy; var won = Turn(s, "hack:drain", target: B, rolls: D20(11, 10)); Assert.Equal((108m, energy), (Body(won, B).Charge, CombatValidation.Sheet(won, B).CurrentEnergy)); Assert.False(Encounter(won).Turn!.MainAvailable);
    }
    [Fact]
    public void Desligar_encerra_o_sustentado_e_nao_se_repete_em_seguida()
    {
        var s = Fight(new(Intruder, Hacks: Know("down")), new(Double), aFirst: false); s = Turn(s, Sys(s, B)); s = Pass(s); s = Cy2(s, A); s = Turn(s, "hack:down", target: B, rolls: D20(20, 1));
        Assert.Empty(Body(s, B).Active ?? []); Assert.False(CyberneticsRules.SystemWorks(s, Body(s, B), Encounter(s))); Assert.Equal(1, P(s, B).ReactionLimit); s = Pass(s); Assert.Equal("cyber_unavailable", Refused(s, Sys(s, B)));
        s = Pass(s); s = Pass(s); Assert.False(CyberneticsRules.SystemWorks(s, Body(s, B), Encounter(s))); Assert.Equal(3, Encounter(s).Round);
        s = Round(s); Assert.True(CyberneticsRules.SystemWorks(s, Body(s, B), Encounter(s))); s = Pass(s); Assert.Equal("cyber_target_protected", Refused(s, "hack:down", target: B)); s = Round(s); s = Pass(s); Assert.Null(Refused(s, "hack:down", target: B));
        static CampaignState Cy2(CampaignState s, Guid id) => CyberneticsRules.Store(s, Body(s, id) with { Charge = 135 });
    }
    [Fact]
    public void Peca_mirada_desliga_ou_perde_integridade()
    {
        var skin = Part("skin", [Always(PhysicalReduction, .5m)]); var s = Fight(new(Intruder, Hacks: Know("block", "short")), new(Plain, Parts: [skin])); var unit = Body(s, B).Implants!.Single(); Assert.Equal("cyber_target_unit_required", Refused(s, "hack:block", target: B));
        var off = Turn(s, "hack:block", target: B, unit: unit.Id, rolls: D20(20, 1)); Assert.False(CyberneticsRules.UnitWorks(off, Body(off, B), unit, Encounter(off))); Assert.True(CyberneticsRules.SystemWorks(off, Body(off, B), Encounter(off)));
        var worn = Turn(s, "hack:short", target: B, unit: unit.Id, rolls: D20(20, 1)); Assert.Equal((1600m, 1200m), (unit.Integrity, Body(worn, B).Implants!.Single().Integrity));
    }
    [Fact]
    public void Interferencia_dura_um_turno_do_alvo_em_qualquer_ordem()
    {
        foreach (var first in new[] { true, false })
        {
            var s = Fight(new(Intruder, Hacks: Know("jam")), new(Plain), aFirst: first); if (!first) s = Pass(s); s = Turn(s, "hack:jam", target: B, rolls: D20(20, 1)); s = Pass(s); var weak = Last(Hit(s, natural: 10)).AttackTotal; s = Pass(s); if (Encounter(s).Turn!.CharacterId == A) s = Pass(s);
            Assert.Equal(B, Encounter(s).Turn!.CharacterId); Assert.Equal(5, Last(Hit(s, natural: 10)).AttackTotal - weak);
        }
    }
    [Fact]
    public void Resposta_anula_ou_devolve_uma_vez_so()
    {
        var s = Fight(new(Intruder, Hacks: Know("drain", "mirror")), new(Intruder, Hacks: Know("counter", "mirror"))); s = Turn(s, "hack:drain", target: B); Assert.Equal("quickhack", Encounter(s).Pending!.Kind);
        var ignored = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: D20(20, 1))); Assert.Equal(108, Body(ignored, B).Charge); Assert.Equal(0, P(ignored, B).ReactionsUsed);
        var stopped = Do(s, new(CombatAction.React, ActorId: B, CyberId: "hack:counter", PhysicalRolls: D20(20, 1))); Assert.Equal((115m, 125m, 1), (Body(stopped, B).Charge, Body(stopped, A).Charge, P(stopped, B).ReactionsUsed)); Assert.Null(Encounter(stopped).Pending);
        var back = Do(s, new(CombatAction.React, ActorId: B, CyberId: "hack:mirror", PhysicalRolls: D20(20, 1))); Assert.Equal((90m, 100m), (Body(back, B).Charge, Body(back, A).Charge)); Assert.Null(Encounter(back).Pending);
        var failed = Do(s, new(CombatAction.React, ActorId: B, CyberId: "hack:counter", PhysicalRolls: D20(5, 5, 20, 1))); Assert.Equal(92, Body(failed, B).Charge);
    }
    [Fact]
    public void Dano_tecnologico_vontade_e_rede()
    {
        var s = Fight(new(Intruder, Hacks: Know("burn", "lethal", "net", "jam")), new(Plain)); var hp = CombatValidation.Sheet(s, B).CurrentHp!.Value; var max = SheetRules.HpMaximum(CombatValidation.Sheet(s, B));
        Assert.Equal(hp - Math.Floor(max * .2m), CombatValidation.Sheet(Turn(s, "hack:burn", target: B, rolls: D20(20, 1)), B).CurrentHp); Assert.Equal(hp, CombatValidation.Sheet(Turn(s, "hack:lethal", target: B, rolls: D20(2, 1, 20)), B).CurrentHp);
        Assert.Equal(hp - Math.Floor(max * .5m), CombatValidation.Sheet(Turn(s, "hack:lethal", target: B, rolls: D20(20, 1, 1)), B).CurrentHp);
        Assert.Equal("cyber_inner_required", Refused(s, "hack:net", target: B)); var net = Turn(s, "hack:net", targets: [B], inner: "jam", rolls: D20(20, 1)); Assert.Equal(80, Body(net, A).Charge); Assert.Contains(Body(net, B).Effects!, e => e.QuickhackId == "jam");
    }
    [Fact]
    public void Escanear_mostra_o_corpo_so_para_quem_escaneou()
    {
        var s = Fight(new(Intruder, Hacks: Know("scan")), new(Plain, Parts: [Part("skin", [])])); s = Turn(s, "hack:scan", target: B, rolls: D20(20, 1)); var seen = CyberneticsEngine.Project(s, false, id => id == A)!.Scanned.Single(); Assert.Equal((B, "plain", 1), (seen.CharacterId, seen.System, seen.Implants.Length)); Assert.Single(CyberneticsEngine.Project(s, false, id => id == B)!.Bodies); Assert.Empty(CyberneticsEngine.Project(s, false, id => id == B)!.Scanned);
    }

    // ---- Mente

    private static readonly CyberModel Host = So("host", CyberArchitecture.Symbiosis, [], slots: new(3, 2, 2), mind: true);
    private static CyberMind Mind(bool contained = false, bool attack = true, params string[] hacks) => new("Eco", contained, 1000, 1000, 1000, 100, 100, 135, 135, Know(hacks), MayAttack: attack);
    [Fact]
    public void Mente_age_com_carga_e_acao_proprias_ao_lado_do_corpo()
    {
        var s = Fight(new(Host, Mind: Mind(hacks: "drain")), new(Plain)); s = Turn(s, "mind:drain", target: B, rolls: D20(20, 1)); Assert.Equal((135m, 125m), (Body(s, A).Charge, Body(s, A).Mind!.Charge)); Assert.True(Encounter(s).Turn!.MainAvailable); Assert.Equal("cyber_cooling_down", Refused(s, "mind:drain", target: B)); Assert.True(Last(Hit(s)).Hit);
        Assert.Equal("cyber_energy_requires_master", Refused(Fight(new(Host, Rank: 5, Mind: Mind(hacks: "drain")), new(Plain)), "mind:drain", true, B));
    }
    [Fact]
    public void Mente_contida_nao_guarda_nem_executa_o_proibido_e_vaga_e_teto()
    {
        var s = Table(new(Host), new()); CyberChange Put(CyberMind mind) => new(CyberAction.SetMind, "x", A, Mind: mind);
        Assert.Equal("cyber_mind_library_invalid", No(s, Put(Mind(true, true, "lethal")))); Assert.Null(No(s, Put(Mind(false, true, "lethal")))); Assert.Equal("cyber_mind_library_invalid", No(s, Put(Mind(true, false, "drain")))); Assert.Null(No(s, Put(Mind(true, false, "wall"))));
        Assert.Equal("cyber_mind_library_invalid", No(s, Put(Mind(false, true, "drain", "block", "jam", "wall")))); Assert.Equal("cyber_mind_invalid", No(Table(new(Plain), new()), Put(Mind())));
    }

    // ---- Revisões e compatibilidade depois da cirurgia

    private static CampaignState Turned(CampaignState s) => s with { Cybernetics = s.Cybernetics! with { Catalog = s.Cybernetics.Catalog with { Models = [.. s.Cybernetics.Catalog.Models!.Reverse()], Quickhacks = [.. s.Cybernetics.Catalog.Quickhacks!.Reverse()] } } };
    [Fact]
    public void Quickhack_instalado_cobra_e_executa_a_propria_revisao()
    {
        var old = Fight(new(Intruder, Hacks: Know("drain")), new(Plain));
        // A revisão nova custa e drena muito mais. Quem já tinha a antiga continua com a antiga.
        var next = Cy(old, new(CyberAction.Import, "Fixture", Catalog: new(Quickhacks: [Hack("drain", 2, [new(QuickhackStepKind.DrainCharge, .9m)], charge: 70) with { Version = "test-2" }])));
        foreach (var s in new[] { old, next, Turned(next) })
        {
            var done = Turn(s, "hack:drain", target: B, rolls: D20(20, 1)); Assert.Equal((125m, 108m), (Body(done, A).Charge, Body(done, B).Charge));
            var rest = s with { Encounters = [Encounter(s) with { Ended = true }] };
            Assert.Equal(125, Body(Cy(rest, new(CyberAction.Use, "Fixture", A, UnitId: "drain")), A).Charge);
        }
        // Só quem escreve a revisão nova na biblioteca passa a pagar por ela.
        var updated = Cy(Turned(next) with { Encounters = null }, new(CyberAction.LearnQuickhack, "Fixture", A, Quickhacks: [new("drain", "test-2")]));
        Assert.Equal(65, Body(Cy(updated, new(CyberAction.Use, "Fixture", A, UnitId: "drain")), A).Charge);
    }
    [Fact]
    public void Ativacao_em_area_fica_presa_a_revisao_do_pacote_que_a_trouxe()
    {
        var pulse = Part("pulse", [], new(CyberCost.Main, 20, QuickhackId: "drain", Radius: 5));
        var old = Fight(new(Plain, Parts: [pulse]), new(Plain)); Assert.Equal(V, CyberneticsRules.Model(old, Body(old, A).Implants![0]).Activation!.QuickhackVersion);
        var strong = Hack("drain", 2, [new(QuickhackStepKind.DrainCharge, .9m)]) with { Version = "test-2" };
        var next = Cy(old, new(CyberAction.Import, "Fixture", Catalog: new(Quickhacks: [strong])));
        foreach (var s in new[] { old, next, Turned(next) }) Assert.Equal(108, Body(Turn(s, Unit(s, A, "pulse"), rolls: D20(20, 1)), B).Charge);
        // O pacote com duas revisões precisa dizer qual delas a peça usa.
        CyberChange Pack(string? version) => new(CyberAction.Import, "Fixture", Catalog: new([pulse with { Version = "test-2", Activation = pulse.Activation! with { QuickhackVersion = version } }], Quickhacks: [Hacks[0], strong]));
        Assert.Equal("cyber_catalog_reference_ambiguous", No(next, Pack(null))); Assert.Null(No(next, Pack("test-2"))); Assert.Equal("cyber_catalog_reference_unknown", No(next, Pack("test-9")));
        // Repetir a importação antiga, ainda sem a revisão escrita, é aceito.
        Assert.Null(No(next, new(CyberAction.Import, "Fixture", Catalog: new([pulse], Quickhacks: [Hacks[0]]))));
        // Peça gravada antes desta regra: com uma revisão só, resolve; com duas, não adivinha.
        CampaignState Legacy(CampaignState s) => s with { Cybernetics = s.Cybernetics! with { Catalog = s.Cybernetics.Catalog with { Models = [.. s.Cybernetics.Catalog.Models!.Select(m => m.Id == "pulse" ? m with { Activation = m.Activation! with { QuickhackVersion = null } } : m)] } } };
        Assert.Null(Refused(Legacy(old), Unit(old, A, "pulse"))); Assert.Equal("cyber_unavailable", Refused(Legacy(next), Unit(next, A, "pulse")));
    }

    private static CampaignState With(CampaignState s, Func<SheetState, SheetState> change) => s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = change(c.Sheet!) } : c)] };
    private static CampaignState Identity(CampaignState s, RacialOrigin origin)
    { var r = SheetRules.Change(CombatValidation.Sheet(s, A), new(SheetAction.RecordRacialIdentity, RacialIdentity: new(origin, null, null, "Fixture"), Reason: "Fixture"), true, [], null); Assert.True(r.IsSuccess, r.Error); return With(s, _ => r.Value!); }
    [Fact]
    public void Tecnica_inata_que_chega_depois_desliga_sem_apagar_e_volta_quando_e_selada()
    {
        var arm = Part("arm", [Always(AttributeFraction, .1m, AttributeKind.Strength), Always(CarryFraction, .5m, matter: true)]); var s = Cy(Table(new(Plain, Parts: [arm], Defects: ["leak"]), new()), new(CyberAction.SetCharge, "x", A, Amount: 50)); s = Import(s, Part("leg", []));
        Assert.Equal(1100, Attribute(s, A, AttributeKind.Strength)); var body = Body(s, A);
        var gifted = With(s, x => x with { ManagedAccess = new(true, false) }); gifted = CyberneticsRules.Settle(gifted, gifted);
        // Cirurgia, carga, integridade e defeito ficam; a assistência para, a matéria continua no lugar.
        Assert.Equal(body, Body(gifted, A)); Assert.Equal(1000, Attribute(gifted, A, AttributeKind.Strength)); Assert.Contains(CyberneticsRules.Read(gifted, body, null), r => r.Property.Kind == CarryFraction);
        Assert.Equal("cyber_innate_active", CyberneticsEngine.Project(gifted, true, _ => true)!.Bodies[0].Blocked);
        // Quem joga vê desligado, sem a razão: ela pode ser um segredo da ficha.
        var seen = CyberneticsEngine.Project(gifted, false, id => id == A)!.Bodies[0]; Assert.Null(seen.Blocked); Assert.False(seen.System.Working); Assert.False(seen.Implants[0].Working);
        Assert.Equal("cyber_innate_active", No(gifted, new(CyberAction.InstallImplant, "x", A, ModelId: "leg", ModelVersion: V))); Assert.Equal("cyber_innate_active", No(gifted, new(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: V, ApproveOrigin: true)));
        // Remover continua possível, e selar a técnica devolve tudo como estava.
        Assert.Null(No(gifted, new(CyberAction.RemoveImplant, "x", A, UnitId: body.Implants![0].Id)));
        var sealed_ = With(gifted, x => x with { ManagedAccess = new(false, false) }); Assert.Equal(1100, Attribute(CyberneticsRules.Settle(sealed_, sealed_), A, AttributeKind.Strength));
    }
    [Fact]
    public void Origem_registrada_depois_da_cirurgia_segue_a_mesma_regra()
    {
        var s = Table(new(Double), new()); var hybrid = Identity(s, RacialOrigin.Hybrid);
        Assert.Equal("cyber_origin_requires_gm", CyberneticsEngine.Project(hybrid, true, _ => true)!.Bodies[0].Blocked); Assert.False(CyberneticsRules.SystemWorks(hybrid, Body(hybrid, A), null));
        Assert.Contains(Refused(Clash(hybrid), Sys(hybrid, A)), new[] { "cyber_unavailable" });
        var approved = Cy(hybrid, new(CyberAction.ApproveOrigin, "Confirmado pelo mestre", A)); Assert.True(CyberneticsRules.SystemWorks(approved, Body(approved, A), null)); Assert.Equal("cyber_origin_not_pending", No(approved, new(CyberAction.ApproveOrigin, "x", A)));
        // A troca de sistema mantém o que o mestre já autorizou, e a autorização vale só para aquela origem.
        Assert.Null(No(approved, new(CyberAction.InstallSystem, "x", A, ModelId: "plain", ModelVersion: V, Rarity: 4)));
        Assert.NotNull(CyberneticsRules.Blocked(With(approved, x => x with { RacialIdentity = x.RacialIdentity! with { Origin = RacialOrigin.Profane } }), Body(approved, A)));
        foreach (var pure in new[] { RacialOrigin.PureDemon, RacialOrigin.PureGoddess })
        { var turned = Identity(s, pure); Assert.Equal("cyber_origin_incompatible", CyberneticsRules.Blocked(turned, Body(turned, A))); Assert.Equal("cyber_origin_not_pending", No(turned, new(CyberAction.ApproveOrigin, "x", A))); }
        Assert.Null(CyberneticsRules.Blocked(Identity(s, RacialOrigin.Human), Body(s, A)));
    }
    [Fact]
    public void Ativacao_em_curso_termina_quando_o_corpo_deixa_de_ser_compativel()
    {
        var s = Fight(new(Double)); s = Turn(s, Sys(s, A)); Assert.Single(Body(s, A).Active!);
        s = Pass(With(s, x => x with { ManagedAccess = new(true, false) })); Assert.Empty(Body(s, A).Active ?? []); Assert.NotNull(Body(s, A).System);
    }

    // ---- O que quem joga não descobre

    [Fact]
    public void Defeito_oculto_nao_aparece_no_efeito_nem_na_condicao_e_a_integridade_e_so_uma_faixa()
    {
        var s = Fight(new(Double, Defects: ["tired"])); var unit = Body(s, A).System with { Condition = CyberCondition.Counterfeit, Integrity = 700, Provenance = "desmanche" }; s = CyberneticsRules.Store(s, Body(s, A) with { System = unit });
        s = Do(Turn(s, Sys(s, A)), new(CombatAction.EndCyber, ActorId: A, CyberId: Sys(s, A)));
        CyberBodyView See(CampaignState at, bool gm) => CyberneticsEngine.Project(at, gm, id => id == A)!.Bodies.First(b => b.CharacterId == A);
        var player = See(s, false); var json = System.Text.Json.JsonSerializer.Serialize(player); Assert.DoesNotContain("tired", json); Assert.DoesNotContain("700", json); Assert.DoesNotContain("desmanche", json);
        Assert.Equal("danificado", player.System.IntegrityBand); Assert.Null(player.System.Integrity); Assert.Null(player.System.Condition); Assert.StartsWith("Reação inesperada: ", Assert.Single(player.Effects), StringComparison.Ordinal);
        // O registro do combate também não conta.
        Assert.DoesNotContain("tired", System.Text.Json.JsonSerializer.Serialize(Encounter(s).Events));
        var gm = See(s, true); Assert.Equal((700m, CyberCondition.Counterfeit), (gm.System.Integrity!.Value, gm.System.Condition!.Value)); Assert.StartsWith("tired: ", Assert.Single(gm.Effects), StringComparison.Ordinal);
        // Diagnosticado, o nome aparece para os dois.
        var known = CyberneticsRules.Store(s, Body(s, A) with { System = Body(s, A).System with { Defects = [.. Body(s, A).System.Defects!.Select(d => d with { Known = true })] } }); Assert.StartsWith("tired: ", Assert.Single(See(known, false).Effects), StringComparison.Ordinal);
    }

    // ---- Peça do comércio

    [Fact]
    public void Instalar_da_mochila_exige_a_peca_exata()
    {
        ItemModel Box(string id, string version, int rarity) => new(id, version, id, ItemKind.Tool, "fixture", true, MaximumIntegrity: 10, Rarity: rarity); var arm = Part("arm", []) with { Items = [new("kit-raro", "1", 2)] };
        var boxes = new[] { Box("kit-raro", "1", 2), Box("kit-raro", "2", 2), Box("kit-raro-falso", "1", 2), Box("kit", "1", 2) }; var s = Import(Table(new(Plain), new()), arm);
        s = s with { Assets = new(Catalog: new(Items: boxes), Items: [.. boxes.Select((m, i) => new ItemInstance("i" + i, m.Id, m.Version, m.Name, A, "mochila", null, 10))]) };
        CyberChange From(string item, int rarity = 2) => new(CyberAction.InstallImplant, "x", A, ModelId: "arm", ModelVersion: V, Rarity: rarity, ItemId: item);
        foreach (var wrong in new[] { From("i1"), From("i2"), From("i3"), From("i0", 3), From("nada") }) Assert.Equal("cyber_item_incompatible", No(s, wrong));
        Assert.All(s.Assets!.Items!, i => Assert.Equal(1, i.Quantity));
        var done = Cy(s, From("i0")); Assert.Equal([0, 1, 1, 1], done.Assets!.Items!.Select(i => i.Quantity)); Assert.Equal(2, Body(done, A).Implants![0].Rarity);
        // Sem peça, é a instalação direta do mestre, em qualquer raridade do modelo.
        Assert.Null(No(s, new(CyberAction.InstallImplant, "x", A, ModelId: "arm", ModelVersion: V, Rarity: 4)));
    }
}
