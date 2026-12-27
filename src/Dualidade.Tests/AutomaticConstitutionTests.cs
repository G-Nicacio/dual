using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// CON que vem de peça e de implante, com e sem Trwanie. O máximo de referência é 1.000, e 400 sem o implante.
public sealed class AutomaticConstitutionTests
{
    private const string V = "test-1";
    private static readonly CyberActivation Hold = new(CyberCost.Main, 10, 10, 1, 3);
    private static CyberModel System(params CyberProperty[] properties) => new("so", V, "so", CyberKind.OperatingSystem, "fixture", [0], 100, 10, properties, true, CyberArchitecture.Neutral, 100);
    private static CyberModel Heart(CyberPhase phase = CyberPhase.Passive, CyberActivation? hold = null) => new("coracao", V, "coração", CyberKind.Implant, "fixture", [0], 100, 1,
        [new(CyberPropertyKind.AttributeFraction, 2, phase, AttributeKind.Constitution, 200)], true, Activation: hold);
    private static CampaignState Cy(CampaignState s, CyberChange c) { var r = CyberneticsEngine.Apply(s, Guid.NewGuid(), c); Assert.True(r.IsSuccess, r.Error); return Close(r.Value!); }
    private static CampaignState Close(CampaignState s) => AttributeBonusRules.Settle(s, s);
    private static CampaignState With(CampaignState s, SheetState sheet) => s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c)] };
    private static SheetState Of(CampaignState s) => Character(s, A);
    private static (decimal Hp, decimal Maximum) Hp(CampaignState s) => (Of(s).CurrentHp!.Value, SheetRules.HpMaximum(Of(s)));
    private static CampaignState Hurt(CampaignState s, decimal amount, string id) { var r = HealthRules.Damage(Of(s), new(HealthAction.Damage, amount, Origin: "Fixture"), id, 0); Assert.True(r.IsSuccess, r.Error); return With(s, r.Value!); }
    private static CampaignState Freeze(CampaignState s, string source = "Fixture") => With(s, TrwanieRules.Begin(Of(s), source, 0).Value!);
    private static CampaignState Thaw(CampaignState s, string id = "fim") { var r = TrwanieRules.End(Of(s), id, 1); Assert.True(r.IsSuccess, r.Error); Assert.True(EnergyRules.Validate(r.Value!).IsSuccess); return Close(With(s, r.Value!)); }
    private static CampaignState Reload(CampaignState s) => JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;

    // Deusa pura não recebe implante. Um Híbrido assimilado recebe, com o aceite do mestre, e a técnica continua dele.
    private static CampaignState Hybrid(CampaignState s, Func<CampaignState, CampaignState> surgery)
    {
        s = surgery(With(s, Of(s) with { RacialIdentity = null })); s = With(s, Of(s) with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Assimilation, "Fixture") });
        return CyberneticsRules.Store(s, CyberneticsRules.Body(s, A)! with { ApprovedOrigin = RacialOrigin.Hybrid });
    }
    private static CampaignState Body(CampaignState s, CyberModel heart, decimal hp = 600)
    {
        var sheet = Of(s); sheet = sheet with { Attributes = [.. sheet.Attributes.Select(a => a.Kind == AttributeKind.Constitution ? a with { NaturalValue = 120, InvestedPoints = 0 } : a)] };
        sheet = sheet with { CurrentHp = SheetRules.HpMaximum(sheet) }; sheet = sheet with { Resources = (sheet.Resources ?? new(ControlOverride: 1, Policies: [])) with { Health = HealthRules.Initialize(sheet) }, Survival = new(SurvivalCategory.Player) };
        Assert.Equal(400, sheet.CurrentHp);
        // A cirurgia é de fora do combate; o encontro volta depois dela.
        var fights = s.Encounters; s = s with { Encounters = null };
        s = Cy(Cy(With(s, sheet), new(CyberAction.Import, "Fixture", Catalog: new([System(), heart]))), new(CyberAction.InstallSystem, "Fixture", A, ModelId: "so", ModelVersion: V));
        s = Cy(s, new(CyberAction.InstallImplant, "Fixture", A, ModelId: "coracao", ModelVersion: V)) with { Encounters = fights };
        return heart.Properties[0].Phase == CyberPhase.Passive && hp < 1000 ? Hurt(s, 1000 - hp, "antes") : s;
    }
    private static CampaignState Passive(decimal hp = 600) => Body(new(Guid.NewGuid(), "CON", 0, [], [new(A, "Ficha", "", "", "", true, null, Sheet: TrwanieTests.Wounded())], [], [], [], [], [], [], [], Timeline: new()), Heart(), hp);
    private static string Unit(CampaignState s) => CyberneticsRules.Body(s, A)!.Implants!.Single().Id;
    private static CampaignState Remove(CampaignState s) => Cy(s, new(CyberAction.RemoveImplant, "Fixture", A, UnitId: Unit(s)));
    private static CampaignState Install(CampaignState s) => Cy(s, new(CyberAction.InstallImplant, "Fixture", A, ModelId: "coracao", ModelVersion: V));
    private static CampaignState Integrity(CampaignState s, bool system, decimal value) { var body = CyberneticsRules.Body(s, A)!; return Close(CyberneticsRules.Store(s, system ? body with { System = body.System with { Integrity = value } } : body with { Implants = [body.Implants!.Single() with { Integrity = value }] })); }

    // O caso de aceite: 600/1.000, a perda leva o teto a 400, 200 de dano na fila, encerra em 400/600.
    [Theory]
    [InlineData("retirar")]
    [InlineData("quebrar")]
    [InlineData("sistema")]
    public void Perder_o_implante_na_Trwanie_acerta_o_teto_antes_da_divida(string how)
    {
        CampaignState Lose(CampaignState s) => how == "retirar" ? Remove(s) : Integrity(s, how == "sistema", 0);
        CampaignState Regain(CampaignState s) => how == "retirar" ? Install(s) : Integrity(s, how == "sistema", 100);
        var s = Passive(); Assert.Equal((600m, 1000m), Hp(s)); s = Lose(Freeze(s)); Assert.Equal((600m, 400m), Hp(s)); Assert.Equal(400, Of(s).Resources!.Health!.LastMaximum); Assert.True(Of(s).Resources!.Health!.Frozen);
        s = Thaw(Reload(Hurt(s, 200, "fila"))); Assert.Equal((400m, 600m), Hp(s)); Assert.Equal(LifeState.Alive, Of(s).Resources!.Health!.Life); Assert.False(Of(s).Resources!.Health!.RequiresArbitration);
        // Nenhum comando seguinte cobra a perda outra vez.
        for (var i = 0; i < 3; i++) { s = Close(Reload(s)); Assert.Equal((400m, 600m), Hp(s)); }
        // Devolver a peça reabre o teto sem curar; as parcelas de dano são só as da fila.
        s = Regain(s); Assert.Equal((400m, 1000m), Hp(s)); var health = Of(s).Resources!.Health!; Assert.Equal((200m, 400m), (health.Parcels!.Sum(p => p.Remaining), health.UnattributedDeficit)); Assert.True(Assert.Single(health.MaximumNeutralizations!).Released);
        // Com o vínculo encerrado, uma perda nova é uma perda comum.
        Assert.Equal((0m, 400m), Hp(Lose(s)));
    }

    [Fact]
    public void Teto_sobe_e_desce_durante_a_Trwanie_sem_tocar_no_HP()
    {
        var bare = Remove(Passive(1000)); Assert.Equal((400m, 400m), Hp(bare)); var s = Freeze(Hurt(bare, 100, "antes"));
        s = Install(s); Assert.Equal((300m, 1000m), Hp(s)); s = Remove(s); Assert.Equal((300m, 400m), Hp(s)); s = Thaw(s); Assert.Equal((300m, 400m), Hp(s)); Assert.Null(Of(s).Resources!.Health!.MaximumNeutralizations);
        // Instalado durante e mantido: o teto novo vale, sem cura.
        s = Thaw(Install(Freeze(Hurt(bare, 100, "antes")))); Assert.Equal((300m, 1000m), Hp(s));
    }

    [Fact]
    public void Peca_vestida_segue_a_mesma_ordem()
    {
        var belt = new ItemModel("cinturao", V, "cinturão", ItemKind.Accessory, "fixture", true, MaximumIntegrity: 100, Rarity: 4, Attribute: new(AttributeKind.Constitution, "corpo"));
        CampaignState Bag(CampaignState s, string position, decimal integrity = 100) => Close(s with { Assets = s.Assets! with { Items = [s.Assets.Items![0] with { Position = position, Integrity = integrity }] } });
        // 15% de 120 são 18 de CON, 54 de HP: 1.054 vestido.
        var s = Passive() with { Assets = new(Catalog: new(Items: [belt]), Items: [new("cinto", belt.Id, V, belt.Name, A, "mochila", null, 100)]) }; s = Bag(s, "vestido"); Assert.Equal((654m, 1054m), Hp(s));
        // Sobra a parte que cabe no teto novo: o implante fica e só a peça sai.
        var high = Bag(Freeze(With(s, Of(s) with { CurrentHp = 1054, Resources = Of(s).Resources! with { Health = Of(s).Resources!.Health! with { Parcels = null } } })), "mochila"); Assert.Equal((1054m, 1000m), Hp(high));
        high = Thaw(Hurt(high, 100, "fila")); Assert.Equal((954m, 1054m), Hp(high)); Assert.Equal((954m, 1054m), Hp(Bag(high, "vestido"))); Assert.Equal((900m, 1000m), Hp(Bag(Bag(high, "vestido"), "vestido", 0)));
        // Saem os dois; a peça volta antes do implante e cabe inteira na parte neutralizada, então nada muda até o teto passar de 654.
        s = Remove(Bag(Freeze(s), "vestido", 0)); Assert.Equal((654m, 400m), Hp(s)); s = Thaw(Hurt(s, 200, "fila")); Assert.Equal((454m, 654m), Hp(s));
        s = Bag(s, "vestido"); Assert.Equal((454m, 654m), Hp(s)); s = Bag(s, "mochila"); Assert.Equal((454m, 654m), Hp(s)); s = Install(s); Assert.Equal((454m, 1000m), Hp(s)); Assert.False(Of(s).Resources!.Health!.RequiresArbitration);
        s = Bag(s, "vestido"); Assert.Equal((454m, 1054m), Hp(s)); Assert.True(Of(s).Resources!.Health!.MaximumNeutralizations!.Single().Released);
    }

    [Fact]
    public void Segunda_Trwanie_e_nivel_novo_convivem_com_o_vinculo()
    {
        var s = Thaw(Hurt(Remove(Freeze(Passive())), 200, "fila")); s = Thaw(Freeze(s), "de novo"); Assert.Equal((400m, 600m), Hp(s)); Assert.Single(Of(s).Resources!.Health!.MaximumNeutralizations!);
        // A mesa ainda pode mexer na CON de quem perdeu uma peça.
        var change = SheetRules.Change(Of(s), new(SheetAction.AddModifier, Modifier: new("bencao", AttributeKind.Constitution, ModifierLayer.Temporary, ModifierOperation.Add, 10), Reason: "Fixture"), true, [], null);
        Assert.True(change.IsSuccess, change.Error); Assert.Equal((430m, 630m), Hp(With(s, change.Value!)));
        Assert.Equal((430m, 1030m), Hp(Install(With(s, change.Value!))));
    }

    // Só as fontes de CON e a conciliação, sem cirurgia no caminho: 400 de base, e cada ponto de CON vale 3 de HP.
    private static SheetState Gear(SheetState sheet, params (string Id, decimal Value)[] worn) => AttributeBonusRules.Vitality(sheet, sheet with
    {
        Modifiers = [.. sheet.Modifiers.Where(m => !m.Id.StartsWith(EquipmentAttributeRules.ModifierPrefix)), .. worn.Select(w => new AttributeModifier(EquipmentAttributeRules.ModifierPrefix + w.Id, AttributeKind.Constitution, ModifierLayer.Temporary, ModifierOperation.Add, w.Value))]
    });
    private static (decimal, decimal) Vital(SheetState s) => (s.CurrentHp!.Value, SheetRules.HpMaximum(s));
    private static SheetState Bare() => Of(Remove(Passive(1000)));
    private static SheetState End(SheetState s, string id) { var r = TrwanieRules.End(s, id, 1); Assert.True(r.IsSuccess, r.Error); Assert.True(EnergyRules.Validate(r.Value!).IsSuccess); return JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(r.Value!))!; }
    private static SheetState Begin(SheetState s) => TrwanieRules.Begin(s, "Fixture", 0).Value!;
    private static SheetState Wound(SheetState s, decimal amount, string id) { var r = HealthRules.Damage(s, new(HealthAction.Damage, amount, Origin: "Fixture"), id, 0); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
    // Cura completa com o déficit registrado, para o HP chegar ao máximo por caminho legítimo.
    private static SheetState Mend(SheetState s) => s with { CurrentHp = SheetRules.HpMaximum(s), Resources = s.Resources! with { Health = s.Resources!.Health! with { UnattributedDeficit = 0, Parcels = null } } };

    [Fact]
    public void Duas_perdas_em_duas_Trwanies_devolvidas_aos_poucos_nao_baixam_o_teto()
    {
        (string, decimal) big = ("grande", 200), small = ("pequena", 100);
        var s = Wound(Gear(Bare(), big, small), 600, "antes"); Assert.Equal((700m, 1300m), Vital(s));
        s = End(Gear(Begin(s)), "primeira"); Assert.Equal((700m, 700m), Vital(s));
        s = Mend(Gear(s, big)); Assert.Equal((1000m, 1000m), Vital(s));
        s = End(Gear(Begin(s)), "segunda"); Assert.Equal((1000m, 1000m), Vital(s)); Assert.Equal([300m, 300m], s.Resources!.Health!.MaximumNeutralizations!.Select(n => n.Amount));
        // A menor volta sozinha: antes, os dois vínculos descontavam a mesma volta e o teto caía para 700.
        var part = Gear(s, small); Assert.Equal((1000m, 1000m), Vital(part)); Assert.All(part.Resources!.Health!.MaximumNeutralizations!, n => Assert.False(n.Released));
        // Tirar de novo o que voltou não fere nem baixa o que já estava seguro.
        Assert.Equal((1000m, 1000m), Vital(Gear(part)));
        // A maior encerra só o segundo vínculo; as duas encerram os dois e o teto é o natural, sem cura.
        var large = Gear(part, big); Assert.Equal((1000m, 1000m), Vital(large)); Assert.Equal([false, true], large.Resources!.Health!.MaximumNeutralizations!.Select(n => n.Released));
        foreach (var from in new[] { s, part, large }) { var full = Gear(from, big, small); Assert.Equal((1000m, 1300m), Vital(full)); Assert.All(full.Resources!.Health!.MaximumNeutralizations!, n => Assert.True(n.Released)); Assert.Equal(300, full.Resources!.Health!.UnattributedDeficit); Assert.False(full.Resources!.Health!.RequiresArbitration); }
        // Terceira perda sobre as duas: segue a mesma conta.
        var third = End(Gear(Begin(Mend(Gear(large, big, small))), small), "terceira"); Assert.Equal((1300m, 1300m), Vital(third)); Assert.Equal((1300m, 1300m), Vital(Gear(third, big))); Assert.Equal((1300m, 1300m), Vital(Gear(third, big, small)));
    }

    [Fact]
    public void Peca_que_volta_e_sai_de_novo_dentro_da_Trwanie_mantem_o_vinculo()
    {
        (string, decimal) big = ("grande", 200), small = ("pequena", 100);
        var s = End(Gear(Begin(Wound(Gear(Bare(), big, small), 600, "antes"))), "primeira");
        var again = End(Gear(Gear(Begin(s), big, small)), "segunda"); Assert.Equal((700m, 700m), Vital(again)); Assert.False(Assert.Single(again.Resources!.Health!.MaximumNeutralizations!).Released);
        // De volta no encerramento, o vínculo acaba ali e uma perda nova é comum.
        var back = End(Gear(Begin(s), big, small), "segunda"); Assert.Equal((700m, 1300m), Vital(back)); Assert.True(Assert.Single(back.Resources!.Health!.MaximumNeutralizations!).Released); Assert.Equal((100m, 700m), Vital(Gear(back, small)));
    }

    // Sequências sorteadas de vestir, tirar, ferir, curar e entrar e sair da Trwanie, com semente fixa.
    [Fact]
    public void Nenhuma_sequencia_faz_a_volta_de_uma_peca_baixar_o_teto_ferir_ou_curar()
    {
        var start = Bare(); (string, decimal)[] all = [("a", 60), ("b", 40), ("c", 20)]; var overlapped = 0;
        for (var seed = 0; seed < 600; seed++)
        {
            var random = new Random(seed); var worn = all.ToList(); var s = Mend(Gear(start, all)); var trail = $"semente {seed}:";
            for (var step = 0; step < 40 && s.CurrentHp > 0; step++)
            {
                var (hp, maximum) = Vital(s); var frozen = s.Resources!.Health!.Frozen; var kind = random.Next(6); trail += " " + kind;
                if (kind <= 1)
                {
                    var piece = all[random.Next(all.Length)]; var returned = !worn.Remove(piece); if (returned) worn.Add(piece); s = Gear(s, [.. worn]);
                    var (after, top) = Vital(s); Assert.True(returned ? top >= maximum && after >= hp : top <= maximum && after <= hp, trail);
                    // O HP só acompanha a volta de uma perda que o feriu, nunca além do que o teto subiu.
                    Assert.True(after - hp <= Math.Max(0, top - maximum), trail); if (frozen) Assert.Equal(hp, after);
                }
                else if (kind == 2) s = Wound(s, Math.Max(1, decimal.Floor(hp / 10)), $"dano-{step}");
                else if (kind == 3 && !frozen) s = Mend(s);
                else if (kind == 4 && !frozen) s = Begin(s);
                else if (kind == 5 && frozen)
                {
                    var due = s.Resources.Health.Trwanie!.Impacts.Sum(i => i.Components.Sum(c => c.Amount)); s = End(s, $"fim-{step}");
                    Assert.True(Vital(s) == (Math.Max(0, hp - due), Math.Max(maximum, hp)), trail);
                }
                else continue;
                if (s.CurrentHp <= 0) break;
                Assert.True(SheetRules.HpMaximum(s) >= SheetRules.NaturalHpMaximum(s) && (s.Resources!.Health!.Frozen || s.CurrentHp <= SheetRules.HpMaximum(s)), trail);
                if (TrwanieMaximumRules.Links(s).Length > 1) overlapped++;
            }
            if (s.CurrentHp > 0 && !s.Resources!.Health!.Frozen) { s = Gear(s, all); Assert.True(SheetRules.HpMaximum(s) == SheetRules.NaturalHpMaximum(s) && TrwanieMaximumRules.Links(s).Length == 0, trail); }
        }
        Assert.True(overlapped > 200, $"sobrepostos: {overlapped}");
    }

    [Fact]
    public void Perda_e_maldicao_juntas_pedem_decisao()
    {
        var s = Remove(Freeze(Passive())); var cursed = SheetRules.Change(Of(s), new(SheetAction.AddModifier, Modifier: new("curse", AttributeKind.Constitution, ModifierLayer.Permanent, ModifierOperation.Add, -20), Reason: "Fixture"), true, [], null);
        Assert.True(cursed.IsSuccess, cursed.Error); Assert.Equal("trwanie_maximum_sources_require_arbitration", TrwanieRules.End(cursed.Value!, "fim", 1).Error);
    }

    [Fact]
    public void Implante_ligado_que_acaba_com_o_combate_ou_com_a_rodada_entra_antes_da_divida()
    {
        CampaignState Begin(int rank, CyberActivation hold)
        {
            var s = Hybrid(TrwanieLifecycleTests.Ready(rank), x => Body(x, Heart(CyberPhase.Active, hold))); s = Do(s, new(CombatAction.ActivateCyber, ActorId: A, CyberId: "unit:" + Unit(s))); Assert.Equal((1000m, 1000m), Hp(s));
            s = Hurt(s, 400, "antes");
            return Hurt(TrwanieLifecycleTests.Activate(s), 200, "fila");
        }
        var ended = Do(Begin(5, Hold), new(CombatAction.End, Reason: "Fim")); Assert.Equal((400m, 600m), Hp(ended)); Assert.Equal((400m, 600m), Hp(Close(ended)));
        // Os dois vencem na mesma virada, por duração ou por falta de carga.
        foreach (var hold in new[] { Hold with { Rounds = 2 }, Hold with { Maintenance = 200, Rounds = 5 } })
        {
            var s = Begin(0, hold); if (hold.Maintenance == 200) s = CyberneticsRules.Store(s, CyberneticsRules.Body(s, A)! with { Charge = 90 });
            s = TrwanieLifecycleTests.Round(s); if (hold.Rounds == 2) { Assert.True(Of(s).Resources!.Health!.Frozen); Assert.Equal((600m, 1000m), Hp(s)); }
            s = TrwanieLifecycleTests.Round(s); Assert.False(Of(s).Resources!.Health!.Frozen); Assert.Empty(CyberneticsRules.Body(s, A)!.Active ?? []); Assert.Equal((400m, 600m), Hp(s)); Assert.Equal((400m, 600m), Hp(Close(s)));
        }
    }
}

[Collection("PostgreSQL")]
public sealed class AutomaticConstitutionTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    // Pelo comando real, com o banco no meio: instalar, desativar, religar e retirar levam o HP junto uma vez só.
    [PostgresFact]
    public async Task Comando_de_cibernetica_concilia_o_HP_uma_vez()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision($"con-{Guid.NewGuid():N}@dualidade.test", "Mestre", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System); var campaign = await store.Create(gm.Id, Guid.NewGuid(), "CON", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Do(CampaignCommand c) { var r = await service.Execute(campaign, gm, c with { CommandId = Guid.NewGuid(), ExpectedRevision = (await Read()).Revision }); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
        var id = (await Do(new(default, 0, CampaignAction.CreateCharacter, Name: "Ficha"))).CreatedId!.Value;
        Task Sheet(SheetChange c) => Do(new(default, 0, CampaignAction.ChangeSheet, TargetId: id, SheetChange: c));
        Task Health(HealthCommand h) => Do(new(default, 0, CampaignAction.Resources, TargetId: id, ResourceChange: new(ResourceAction.Health, Health: h, Reason: "Fixture")));
        Task Cy(CyberChange c) => Do(new(default, 0, CampaignAction.Cybernetics, TargetId: c.CharacterId, CyberChange: c));
        async Task Expect(decimal hp, decimal maximum) { var sheet = (await Read()).Characters.Single().Sheet!; Assert.Equal((hp, maximum, maximum), (sheet.CurrentHp!.Value, SheetRules.HpMaximum(sheet), sheet.Resources!.Health!.LastMaximum)); }
        await Sheet(new(SheetAction.Initialize)); await Sheet(new(SheetAction.Configure, Secrets: new(EnergyStock: 10000), Attributes: [.. SheetRules.Create().Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? 120 : 10, NaturalBudgetCost = 0 })], Reason: "Fixture"));
        await Sheet(new(SheetAction.SetResourceSnapshot, CurrentHp: 400, CurrentEnergy: 0, Reason: "Fixture")); await Do(new(default, 0, CampaignAction.Resources, TargetId: id, ResourceChange: new(ResourceAction.Initialize, Reason: "Fixture"))); await Expect(400, 400);
        await Cy(new(CyberAction.Import, "Fixture", Catalog: new([new("so", "1", "so", CyberKind.OperatingSystem, "fixture", [0], 100, 10, [], true, CyberArchitecture.Neutral, 100),
            new("coracao", "1", "coração", CyberKind.Implant, "fixture", [0], 100, 1, [new(CyberPropertyKind.AttributeFraction, 2, CyberPhase.Passive, AttributeKind.Constitution, 200)], true)])));
        await Cy(new(CyberAction.InstallSystem, "Fixture", id, ModelId: "so", ModelVersion: "1")); await Expect(400, 400);
        async Task Install() => await Cy(new(CyberAction.InstallImplant, "Fixture", id, ModelId: "coracao", ModelVersion: "1"));
        async Task<CyberUnit> Unit() => (await Read()).Cybernetics!.Bodies!.Single().Implants!.Single();
        async Task Remove() => await Cy(new(CyberAction.RemoveImplant, "Fixture", id, UnitId: (await Unit()).Id));
        await Install(); await Expect(1000, 1000); await Health(new(HealthAction.Damage, 300, Origin: "Fixture")); await Expect(700, 1000);
        await Remove(); await Expect(100, 400); await Install(); await Expect(700, 1000);
        var system = (await Read()).Cybernetics!.Bodies!.Single().System.Id;
        await Cy(new(CyberAction.SetIntegrity, "Fixture", id, UnitId: system, Amount: 0)); await Expect(100, 400); await Cy(new(CyberAction.SetIntegrity, "Fixture", id, UnitId: system, Amount: 100)); await Expect(700, 1000);
        // Trwanie de verdade: 700/1.000, perde o implante, 200 na fila, sai em 500/700 e o comando seguinte não cobra de novo.
        await Health(new(HealthAction.BeginTrwanie, Origin: "Fixture")); await Remove(); await Expect(700, 400); await Health(new(HealthAction.Damage, 200, Origin: "Fila")); await Health(new(HealthAction.EndTrwanie, Origin: "Fixture")); await Expect(500, 700);
        await Do(new(default, 0, CampaignAction.RenameCampaign, Name: "Outro comando")); await Expect(500, 700); await Install(); await Expect(500, 1000);
        // Quem cai por perder o implante não se levanta quando ele volta.
        await Health(new(HealthAction.Damage, 100, Origin: "Fixture")); await Remove(); await Expect(0, 400); await Install(); await Expect(0, 1000); Assert.NotEqual(LifeState.Alive, (await Read()).Characters.Single().Sheet!.Resources!.Health!.Life);
    }
}
