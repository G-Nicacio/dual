using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;
using static Dualidade.Domain.CyberPropertyKind;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Modelos sintéticos: nenhum nome ou número do catálogo da campanha aparece aqui.
public sealed class CandidateCyberneticsTests
{
    private const string V = "test-1";
    private static CyberModel So(string id, CyberArchitecture kind, decimal room = 100, int[]? rarities = null, CyberPurpose purpose = CyberPurpose.Civil, QuickhackSlots? slots = null, bool verified = true, bool mind = false) =>
        new(id, V, id, CyberKind.OperatingSystem, "fixture", rarities ?? [0, 1, 2, 3, 4], room, 1000, [], verified, kind, 100, Slots: slots, Mind: mind, Purpose: purpose);
    private static CyberModel Part(string id, decimal space = 20, string? place = null, int[]? rarities = null, params CyberProperty[] properties) =>
        new(id, V, id, CyberKind.Implant, "fixture", rarities ?? [0, 1, 2, 3, 4], space, 100, properties, true, Occupies: place is null ? null : [place]);
    private static SheetState Strong() { var s = Sheet(1000); return s with { Attributes = [.. s.Attributes.Select(a => a.Kind is AttributeKind.Strength or AttributeKind.Speed ? a with { NaturalValue = 1000 } : a)] }; }
    private static CampaignState Campaign(params CyberModel[] models) =>
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Ciber", 0, [], [], [], [], [], [], [], [], [], Timeline: new(), Cybernetics: new(new(models)));
    private static GenerationSeed Seed(ulong batch = 7) => new(batch, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "template");
    private static CandidateCyberRecipe Recipe(int quality = 0, int rarity = 4, int implants = 10) => new(quality, rarity, implants);
    private static CandidateCyberPlan Plan(CampaignState state, CandidateCyberRecipe recipe, ulong slot = 0, ulong batch = 7)
    {
        var drawn = CandidateCybernetics.Draw(state, Strong(), recipe, Seed(batch), slot); Assert.NotNull(drawn); Assert.Null(drawn.Problem); return drawn.Plan!;
    }

    [Fact]
    public void Mesma_seed_repete_o_conjunto_e_a_previa_nao_toca_na_campanha()
    {
        var state = Campaign([So("a", CyberArchitecture.Neutral), So("b", CyberArchitecture.Acceleration), .. Enumerable.Range(0, 12).Select(i => Part($"p{i}"))]);
        var before = JsonSerializer.Serialize(state);
        var plans = Enumerable.Range(0, 20).Select(slot => JsonSerializer.Serialize(Plan(state, Recipe(), (ulong)slot))).ToArray();
        Assert.Equal(plans, Enumerable.Range(0, 20).Select(slot => JsonSerializer.Serialize(Plan(state, Recipe(), (ulong)slot))));
        Assert.True(plans.Distinct().Count() > 10);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void Nunca_passa_de_capacidade_raridade_preco_lugar_quantidade_ou_lendarias()
    {
        var state = Campaign([So("a", CyberArchitecture.Neutral), So("b", CyberArchitecture.Overdrive, 60), Part("arm-1", 20, "arm"), Part("arm-2", 5, "arm"), .. Enumerable.Range(0, 10).Select(i => Part($"p{i}", 15))]);
        var catalog = state.Cybernetics!.Catalog.Models!;
        for (ulong slot = 0; slot < 150; slot++)
        {
            var open = Plan(state, Recipe(3), slot);
            Assert.True(open.IntegrationUsed <= open.IntegrationMaximum);
            Assert.True(open.Implants.Append(open.System).Count(p => p.Rarity == 4) <= 1);
            Assert.True(open.Implants.Count(p => p.ModelId.StartsWith("arm", StringComparison.Ordinal)) <= 1);
            Assert.Equal(open.Implants.Length, open.Implants.Select(p => p.ModelId).Distinct().Count());
            var tight = Plan(state, Recipe(3, 2, 3) with { MaximumPrice = 6000 }, slot);
            Assert.True(tight.TotalPrice <= 6000 && tight.Implants.Length <= 3 && tight.Implants.Append(tight.System).All(p => p.Rarity <= 2));
            // O preço é o de tabela com o fator de raridade uma vez só.
            Assert.All(tight.Implants.Append(tight.System), p => Assert.Equal(CyberneticsRules.Price(catalog.Single(m => m.Id == p.ModelId), p.Rarity), p.Price));
            Assert.Equal(tight.TotalPrice, tight.Implants.Sum(p => p.Price) + tight.System.Price);
            Assert.DoesNotContain(Plan(state, Recipe() with { MaximumLegendary = 0 }, slot) is var none ? none.Implants.Append(none.System) : [], p => p.Rarity == 4);
        }
    }

    [Fact]
    public void Filtros_do_mestre_valem_e_modelo_nao_conferido_fica_fora()
    {
        var state = Campaign(So("civil", CyberArchitecture.Neutral), So("army", CyberArchitecture.Overdrive, purpose: CyberPurpose.Military), So("draft", CyberArchitecture.Synchrony, verified: false), Part("p"));
        for (ulong slot = 0; slot < 40; slot++)
        {
            Assert.NotEqual("draft", Plan(state, Recipe(), slot).System.ModelId);
            Assert.Equal("army", Plan(state, Recipe() with { Architectures = [CyberArchitecture.Overdrive] }, slot).System.ModelId);
            Assert.Equal("civil", Plan(state, Recipe() with { Purposes = [CyberPurpose.Civil] }, slot).System.ModelId);
            Assert.Empty(Plan(state, Recipe(implants: 0), slot).Implants);
        }
        Assert.Equal("generation_cyber_unavailable", CandidateCybernetics.Draw(state, Strong(), Recipe() with { Architectures = [CyberArchitecture.Synchrony] }, Seed(), 0)!.Problem);
        Assert.Equal("generation_cyber_unavailable", CandidateCybernetics.Draw(state, Strong(), Recipe() with { MaximumPrice = 999 }, Seed(), 0)!.Problem);
        Assert.Equal("generation_cyber_unavailable", CandidateCybernetics.Draw(state with { Cybernetics = null }, Strong(), Recipe(), Seed(), 0)!.Problem);
    }

    [Fact]
    public void Corpo_que_nao_aceita_fica_sem_e_o_hibrido_espera_o_sim_do_mestre()
    {
        var state = Campaign(So("a", CyberArchitecture.Neutral));
        SheetState As(RacialOrigin origin) => Strong() with { RacialIdentity = new(origin, null, null, "Fixture") };
        string? Problem(SheetState sheet, bool approve = false, bool innate = false) => CandidateCybernetics.Draw(state, sheet, Recipe() with { ApproveOrigin = approve }, Seed(), 0, innate)!.Problem;
        Assert.Equal("cyber_origin_incompatible", Problem(As(RacialOrigin.PureDemon), true));
        Assert.Equal("cyber_origin_incompatible", Problem(As(RacialOrigin.PureGoddess), true));
        Assert.Equal("cyber_origin_requires_gm", Problem(As(RacialOrigin.Hybrid)));
        Assert.Null(Problem(As(RacialOrigin.Hybrid), true));
        Assert.Equal("cyber_innate_active", Problem(Strong(), true, true));
    }

    [Fact]
    public void A_chance_deixa_alguns_sem_e_a_busca_melhora_sem_inventar_medida()
    {
        var state = Campaign(So("a", CyberArchitecture.Neutral, 40), Part("strong", 40, null, [0], new CyberProperty(PhysicalDamage, 9, CyberPhase.Passive)), Part("weak", 40, null, [0], new CyberProperty(PhysicalDamage, 1, CyberPhase.Passive)), Part("odd", 40, null, [0], new CyberProperty(Narrative, 0, CyberPhase.Passive, Text: "O mestre conta.")));
        var lucky = Enumerable.Range(0, 400).Count(slot => CandidateCybernetics.Draw(state, Strong(), Recipe() with { Percent = 25 }, Seed(), (ulong)slot) is not null);
        Assert.InRange(lucky, 60, 140);
        int Strongs(int quality) => Enumerable.Range(0, 200).Count(slot => Plan(state, Recipe(quality, 0), (ulong)slot).Implants.Single().ModelId == "strong");
        Assert.InRange(Strongs(0), 35, 100); Assert.True(Strongs(20) > 190);
        Assert.Contains(Enumerable.Range(0, 50).Select(slot => Plan(state, Recipe(0, 0), (ulong)slot)), plan => plan.NotEvaluated.SequenceEqual(["odd"]));
    }

    // Mercenário de elite: sistema lendário escolhido, teto de lendárias e orçamento do mestre, busca no máximo. Uma lendária por ficha é só o padrão.
    [Fact]
    public void Receita_do_mestre_escolhe_o_sistema_e_passa_do_padrao_de_uma_lendaria()
    {
        var state = Campaign([So("alvo", CyberArchitecture.Integration, 400), So("outro", CyberArchitecture.Integration, 400), So("rapido", CyberArchitecture.Acceleration, 400), .. Enumerable.Range(0, 8).Select(i => Part($"l{i}", 20, null, [4]))]);
        var elite = Recipe(100, 4, 5) with { Architectures = [CyberArchitecture.Integration], System = new("alvo", 4), MaximumLegendary = 4, MaximumPrice = 400_000 };
        Assert.True(CandidateCybernetics.Valid(elite)); Assert.False(CandidateCybernetics.Valid(elite with { System = new("alvo", 5) })); Assert.False(CandidateCybernetics.Valid(elite with { System = new(" ") }));
        for (ulong slot = 0; slot < 20; slot++)
        {
            var plan = Plan(state, elite, slot); Assert.Equal(("alvo", 4), (plan.System.ModelId, plan.System.Rarity)); Assert.Equal(3, plan.Implants.Count(p => p.Rarity == 4)); Assert.True(plan.TotalPrice <= 400_000 && plan.IntegrationUsed <= plan.IntegrationMaximum);
            Assert.Empty(Plan(state, elite with { MaximumLegendary = null }, slot).Implants);
        }
        // Escolher o sistema não dispensa os outros limites.
        foreach (var refused in new[] { elite with { MaximumRarity = 3 }, elite with { MaximumLegendary = 0 }, elite with { MaximumPrice = 1 }, elite with { Architectures = [CyberArchitecture.Acceleration] }, elite with { System = new("nenhum") } })
            Assert.Equal("generation_cyber_unavailable", CandidateCybernetics.Draw(state, Strong(), refused, Seed(), 0)!.Problem);
    }

    [Fact]
    public void Procurar_melhor_nao_deixa_o_conjunto_mais_raro()
    {
        // A peça forte só existe em lendário. A busca escolhe entre peças da raridade sorteada, e a conta de raridades é a mesma em qualquer qualidade.
        var state = Campaign([So("a", CyberArchitecture.Neutral, 500), .. Enumerable.Range(0, 3).Select(i => Part($"c{i}", 10, null, [0])), .. Enumerable.Range(0, 3).Select(i => Part($"l{i}", 10, null, [4], new CyberProperty(PhysicalDamage, 9, CyberPhase.Passive)))]);
        for (ulong slot = 0; slot < 60; slot++)
        {
            var (random, sought) = (Plan(state, Recipe(0, 4, 3) with { MaximumLegendary = 9 }, slot), Plan(state, Recipe(60, 4, 3) with { MaximumLegendary = 9 }, slot));
            Assert.Equal(random.System.Rarity, sought.System.Rarity); Assert.Equal(random.Implants.Select(p => p.Rarity).Order(), sought.Implants.Select(p => p.Rarity).Order());
        }
    }

    [Fact]
    public void O_instalado_e_o_da_previa_com_a_mesma_biblioteca()
    {
        QuickhackModel Hack(string id) => new(id, V, id, 2, 10, CyberCost.Main, true, [new(QuickhackStepKind.DrainCharge, .2m)], "fixture", 1, "Texto", Verified: true);
        var state = Campaign(So("deck", CyberArchitecture.Intrusion, slots: new(2, 0, 0)), Part("p"));
        state = state with { Cybernetics = new(state.Cybernetics!.Catalog with { Quickhacks = [.. Enumerable.Range(0, 9).Select(i => Hack($"h{i}"))] }) };
        var id = Guid.NewGuid(); var plan = Plan(state, Recipe());
        Assert.NotEmpty(plan.Quickhacks);
        var installed = CandidateCybernetics.Install(state with { Characters = [new(id, "NPC", "", "", "", false, null, Sheet: Strong())] }, id, plan); Assert.True(installed.IsSuccess, installed.Error);
        var body = CyberneticsRules.Body(installed.Value!, id)!;
        Assert.Equal(plan.Quickhacks.Select(h => h.Id), body.System.Quickhacks!.Select(p => p.Id)); Assert.Equal(plan.Charge, body.Charge); Assert.Equal(plan.Implants.Select(p => p.ModelId), (body.Implants ?? []).Select(i => i.ModelId));
    }

    // Entre a prévia e a confirmação o acervo ganhou operações e uma revisão nova. O que nasce é o que o mestre leu.
    [Fact]
    public void Acervo_que_mudou_depois_da_previa_nao_troca_a_biblioteca()
    {
        QuickhackModel Hack(string id, string version = V, decimal charge = 10) => new(id, version, id, 2, charge, CyberCost.Main, true, [new(QuickhackStepKind.DrainCharge, .2m)], "fixture", 1, "Texto", Verified: true);
        var state = Campaign(So("deck", CyberArchitecture.Intrusion, slots: new(3, 0, 0))); state = state with { Cybernetics = new(state.Cybernetics!.Catalog with { Quickhacks = [.. Enumerable.Range(0, 6).Select(i => Hack($"h{i}"))] }) };
        var plan = Plan(state, Recipe()); var id = Guid.NewGuid(); CampaignState Born(QuickhackModel[] hacks) => state with { Cybernetics = new(state.Cybernetics!.Catalog with { Quickhacks = hacks }), Characters = [new(id, "NPC", "", "", "", false, null, Sheet: Strong())] };
        var grown = Born([.. Enumerable.Range(0, 60).Select(i => Hack($"new{i}")), .. state.Cybernetics!.Catalog.Quickhacks!, .. plan.Quickhacks.Select(h => Hack(h.Id, "test-2", 90))]);
        var body = CyberneticsRules.Body(CandidateCybernetics.Install(grown, id, plan).Value!, id)!; Assert.Equal(plan.Quickhacks.Select(h => new DefinitionPin(h.Id, h.Version)), body.System.Quickhacks);
        Assert.Equal(3, plan.Quickhacks.Length); Assert.All(plan.Quickhacks, h => Assert.Equal(V, h.Version));
        // Sem uma das escolhidas, recusa inteira: nada de completar com outra.
        Assert.Equal("cyber_quickhack_invalid", CandidateCybernetics.Install(Born([.. state.Cybernetics.Catalog.Quickhacks!.Where(h => h.Id != plan.Quickhacks[0].Id)]), id, plan).Error);
        Assert.Equal("cyber_quickhack_invalid", CandidateCybernetics.Install(grown, id, plan with { Quickhacks = plan.Quickhacks[1..] }).Error);
    }

    // A sorte é só da seed: quem não pode ter cibernética continua sorteado, e a recusa aparece como recusa.
    [Fact]
    public void Sorte_favoravel_recusada_nao_vira_instalacao_nem_some()
    {
        var state = Campaign(So("a", CyberArchitecture.Neutral)); var recipe = Recipe() with { Percent = 40 }; var demon = Strong() with { RacialIdentity = new(RacialOrigin.PureDemon, null, null, "Fixture") };
        for (ulong slot = 0; slot < 120; slot++)
        {
            var (human, pure) = (CandidateCybernetics.Draw(state, Strong(), recipe, Seed(), slot), CandidateCybernetics.Draw(state, demon, recipe, Seed(), slot));
            Assert.Equal(human is null, pure is null); if (human is null) continue;
            Assert.NotNull(human.Plan); Assert.Null(pure!.Plan); Assert.Equal("cyber_origin_incompatible", pure.Problem);
        }
    }

    [Theory]
    [InlineData(-1, 0, 0, null)]
    [InlineData(101, 0, 0, null)]
    [InlineData(0, 5, 0, null)]
    [InlineData(0, 0, 61, null)]
    [InlineData(0, 0, 0, -1)]
    public void Receita_fora_do_limite_e_recusada(int quality, int rarity, int implants, int? price) =>
        Assert.False(CandidateCybernetics.Valid(new(quality, rarity, implants, MaximumPrice: price)));

    // ---- Compra do estoque do mundo

    private static (CampaignState State, Guid Id) Shop(decimal stock, params CyberModel[] models)
    {
        var chip = new ItemModel("chip", "1", "Chip", ItemKind.Tool, "fixture", true, WeightKg: 1, Price: 100, MaximumIntegrity: 10, Rarity: 0); var s = EconomyCampaignTests.Campaign(chip);
        s = EconomyCampaignTests.Try(s, new(EconomyAction.SaveProduct, Product: new("chip", "chip", "1", "marca"))); s = EconomyCampaignTests.Try(s, new(EconomyAction.SaveMarket, Market: EconomyCampaignTests.Shelf("clinica", "chip", stock)));
        s = EconomyCampaignTests.Try(s, new(EconomyAction.SaveMarket, Market: EconomyCampaignTests.Shelf("cara", "espada", 5) with { Scarcity = 4 })); var id = Guid.NewGuid();
        return (s with { Characters = [.. s.Characters, new(id, "NPC", "", "", "", false, null, Sheet: Strong())], Cybernetics = new(new(models)) }, id);
    }
    private static ManualEquipmentRow Blade(decimal? maximum = null) => new("sword", "1", "Espada de teste", EquipmentPlacement.PrimaryHand, 1, 1600, 1, 50000, "", maximum);
    [Fact]
    public void Compra_tira_do_estoque_mais_barato_paga_com_o_dinheiro_inicial_e_entrega_a_peca_no_lugar()
    {
        var (s, id) = Shop(1, So("so", CyberArchitecture.Neutral, rarities: [0]) with { Items = [new("chip", "1", 0)] }); var before = JsonSerializer.Serialize(s);
        var plan = CandidateCybernetics.Draw(s, Strong(), Recipe(), Seed(), 0)!.Plan!; var done = StarterPurchases.Buy(s, id, new(["cara", "loja", "clinica"], 10_000_000), [Blade()], plan);
        Assert.Null(done.Plan.Problem); Assert.Equal(before, JsonSerializer.Serialize(s)); Assert.Equal(["loja", "clinica"], done.Plan.Lines.Select(l => l.MarketId)); Assert.Equal(10_000_000, done.Plan.Total + done.Plan.Left);
        Assert.Equal(done.Plan.Left, done.State.Economy!.Wallets!.Single(w => w.CharacterId == id).Digital); Assert.Equal([2m, 0m, 5m], new[] { "loja", "clinica", "cara" }.Select(m => done.State.Economy.Markets!.Single(x => x.Id == m).Stock.Amount!.Value));
        var blade = done.State.Assets!.Items!.Single(i => i.ModelId == "sword"); Assert.Equal((id, "mão", "principal"), (blade.OwnerCharacterId, blade.Position, blade.Slot));
        // A peça comprada é a que vai para o corpo, e a mesma compra sem estoque não acontece.
        var installed = CandidateCybernetics.Install(done.State, id, plan, purchased: done.Implants); Assert.True(installed.IsSuccess, installed.Error); Assert.Equal(0, installed.Value!.Assets!.Items!.Single(i => i.ModelId == "chip").Quantity);
        Assert.Equal("generation_purchase_unavailable", StarterPurchases.Buy(done.State, id, new(["cara", "loja", "clinica"], 10_000_000), [], plan).Plan.Problem);
    }
    [Fact]
    public void Compra_impossivel_diz_o_motivo()
    {
        var (s, id) = Shop(1); string? Why(StarterPurchaseRecipe r, ManualEquipmentRow row) => StarterPurchases.Buy(s, id, r, [row], null).Plan.Problem;
        Assert.Equal("generation_purchase_over_budget", Why(new(["loja"], 10), Blade())); Assert.Equal("generation_purchase_over_budget", Why(new(["loja"], 0), Blade())); Assert.Equal("generation_purchase_unavailable", Why(new(["clinica"], 10_000_000), Blade()));
        Assert.Equal("generation_purchase_new_only", Why(new(["loja"], 10_000_000), Blade(3200))); Assert.Equal("generation_purchase_unavailable", Why(new(["loja"], 10_000_000), Blade() with { Quantity = 9 }));
        Assert.Null(StarterPurchases.Error(s, null)); Assert.Null(StarterPurchases.Error(s, new(["loja"], 0))); Assert.Equal("economy_market_unknown", StarterPurchases.Error(s, new(["nada"], 0))); Assert.Equal("economy_not_enabled", StarterPurchases.Error(s with { Economy = null }, new(["loja"], 0)));
        foreach (var bad in new StarterPurchaseRecipe[] { new([], 0), new(["loja"], -1), new(["loja", "loja"], 0) }) Assert.Equal("generation_purchase_invalid", StarterPurchases.Error(s, bad));
    }

    [PostgresFact]
    public async Task Aptidao_do_gerador_sai_uma_vez_e_so_o_mestre_ve()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db); var gm = await GenerationDraftPersistenceTests.User(db); var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Aptidão fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System); Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"))).IsSuccess);
        var state = await State(); var draft = Guid.NewGuid(); GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        Assert.True((await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 3, 3, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System); var plain = new GenerationStarterRequest(1, state.Revision, review); var bare = (await service.Prepare(campaign, gm, draft, plain)).Value!;
        Assert.DoesNotContain("Aptitude", JsonSerializer.Serialize(plain)); Assert.DoesNotContain("Aptitude", JsonSerializer.Serialize(bare));
        Assert.Equal("generation_aptitude_weights_invalid", (await service.Prepare(campaign, gm, draft, plain with { AptitudeWeights = [50, 40] })).Error);
        var selection = plain with { AptitudeWeights = [0, 50, 0, 50, 0] }; var preview = (await service.Prepare(campaign, gm, draft, selection)).Value!; Assert.Equal(preview.Seal, (await service.Prepare(campaign, gm, draft, selection)).Value!.Seal);
        // Cada NPC tem o próprio sorteio, e nenhum dos pesos zerados sai.
        Assert.All(preview.Candidates, row => { Assert.Equal(SheetCatalog.Masteries.Length, row.Aptitudes!.Length); Assert.All(row.Aptitudes, a => Assert.True(a.Aptitude is MasteryLearningAptitude.Conventional or MasteryLearningAptitude.Prodigy)); });
        Assert.NotEqual(preview.Candidates[0].Aptitudes!, preview.Candidates[1].Aptitudes!);
        var commit = new GenerationStarterCommit(Guid.NewGuid(), preview.Seal, selection); var done = await service.Confirm(campaign, gm, draft, commit); Assert.True(done.IsSuccess, done.Error); await service.Confirm(campaign, gm, draft, commit);
        var after = await State(); Assert.Equal(3 * SheetCatalog.Masteries.Length, after.MasteryAptitudes!.Length);
        foreach (var row in preview.Candidates) { var id = after.Characters.Single(c => c.Name == row.Name).Id; Assert.All(row.Aptitudes!, a => Assert.Equal(a.Aptitude, MasteryAptitudeAuthority.Resolve(after, gm.Id, id, a.MasteryId))); }
        var again = new CampaignCommand(Guid.NewGuid(), after.Revision, CampaignAction.SetMasteryAptitude, TargetId: after.Characters[0].Id, Reason: "Fixture", MasteryAptitude: new("", null, new(DrawRemaining: true))); Assert.Equal("mastery_aptitude_already_set", (await commands.Execute(campaign, gm, again)).Error);
        var player = Guid.NewGuid(); var seen = after with { Members = [.. after.Members, new(player, CampaignRole.Player)], Access = [new(after.Characters[0].Id, player, true)] }; Assert.Null(AccessPolicy.Project(seen, player)!.MasteryAptitudes); Assert.NotNull(AccessPolicy.Project(seen, gm.Id)!.MasteryAptitudes);
    }

    [PostgresFact]
    public async Task Lote_nasce_com_a_cibernetica_da_previa_ou_nao_nasce()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Cyber fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        async Task Do(CampaignCommand command) { var done = await commands.Execute(campaign, gm, command with { CommandId = Guid.NewGuid(), ExpectedRevision = (await State()).Revision }); Assert.True(done.IsSuccess, done.Error); }
        await Do(new(default, 0, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"));
        await Do(new(default, 0, CampaignAction.Cybernetics, CyberChange: new(CyberAction.Import, "Fixture", Catalog: new([So("so", CyberArchitecture.Neutral), Part("p1", 20, null, null, new CyberProperty(AttributeFraction, .10m, CyberPhase.Passive, AttributeKind.Strength)), Part("p2")]))));
        var state = await State(); var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        Assert.True((await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 3, 3, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var plain = new GenerationStarterRequest(1, state.Revision, review);
        // Sem receita, nem o pedido nem a linha mudam de forma, e o selo antigo continua valendo.
        var bare = (await service.Prepare(campaign, gm, draft, plain)).Value!;
        Assert.DoesNotContain("Cybernetics", JsonSerializer.Serialize(plain)); Assert.DoesNotContain("Cybernetics", JsonSerializer.Serialize(bare));
        Assert.Equal("generation_cyber_invalid", (await service.Prepare(campaign, gm, draft, plain with { Cybernetics = Recipe(rarity: 9) })).Error);
        var selection = plain with { Cybernetics = Recipe() };
        var preview = (await service.Prepare(campaign, gm, draft, selection)).Value!;
        Assert.NotEqual(bare.Seal, preview.Seal); Assert.Equal(preview.Seal, (await service.Prepare(campaign, gm, draft, selection)).Value!.Seal);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preview.Seal, plain))).Error);
        Assert.Empty((await State()).Characters); Assert.Empty((await State()).Cybernetics!.Bodies ?? []);

        var done = await service.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preview.Seal, selection)); Assert.True(done.IsSuccess, done.Error);
        var after = await State(); Assert.Equal(3, after.Cybernetics!.Bodies!.Length);
        foreach (var row in preview.Candidates)
        {
            var body = CyberneticsRules.Body(after, after.Characters.Single(c => c.Name == row.Name).Id)!; var plan = row.Cybernetics!.Plan!;
            Assert.Equal((plan.System.ModelId, plan.System.Rarity, plan.Charge), (body.System.ModelId, body.System.Rarity, body.Charge));
            Assert.Equal(plan.Implants.Select(p => (p.ModelId, p.Rarity)), (body.Implants ?? []).Select(i => (i.ModelId, i.Rarity)));
        }
        // O bônus passivo do implante já está na ficha que nasceu.
        foreach (var body in after.Cybernetics.Bodies)
        {
            var strength = SheetRules.Derive(after.Characters.Single(c => c.Id == body.CharacterId).Sheet!).Value!.Single(a => a.Kind == AttributeKind.Strength);
            Assert.Equal(strength.Base + ((body.Implants ?? []).Any(i => i.ModelId == "p1") ? decimal.Truncate(strength.Base * .10m) : 0), strength.Effective);
        }
        // Não vira peça de mochila nem lançamento na carteira de ninguém.
        Assert.Empty(after.Assets?.Items ?? []); Assert.Null(after.Economy);

        // Com a compra pedida, a prévia não toca no estoque, o lote disputa a mesma prateleira e a confirmação grava tudo junto.
        await Do(new(default, 0, CampaignAction.Assets, AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [new ItemModel("chip", "1", "Chip", ItemKind.Tool, "fixture", true, WeightKg: 1, Price: 100, MaximumIntegrity: 10)]), Reason: "Fixture")));
        await Do(new(default, 0, CampaignAction.Cybernetics, CyberChange: new(CyberAction.Import, "Fixture", Catalog: new([So("vendido", CyberArchitecture.Synchrony, rarities: [0]) with { Items = [new("chip", "1", 0)] }]))));
        async Task Trade(EconomyChange change) => await Do(new(default, 0, CampaignAction.Economy, EconomyChange: change with { Reason = "Fixture" }));
        await Trade(new(EconomyAction.Enable, "semente")); var land = (await State()).Economy!.Configuration.Countries[1]; await Trade(new(EconomyAction.SaveCountry, Country: land with { InitialPriceLevel = EconomyValue.Of(1.2m), Basket = [new("tudo", 100)] }));
        await Trade(new(EconomyAction.SaveCorporation, Corporation: new("marca", "Marca", new("marca", 2.5m, 2.7m, 2.6m, .05m, 0)))); await Trade(new(EconomyAction.SaveProduct, Product: new("chip", "chip", "1", "marca")));
        async Task<(Guid Draft, GenerationStarterRequest Selection, GenerationStarterPreview Preview)> Buying(decimal stock)
        {
            await Trade(new(EconomyAction.SaveMarket, Market: EconomyCampaignTests.Shelf("clinica", "chip", stock) with { CountryId = land.Id })); var now = await State(); var id = Guid.NewGuid();
            GenerationQuickReviewRow[] rows = [.. Enumerable.Range(0, 2).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"Cliente {slot}"))];
            Assert.True((await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, new(now.Revision, "9", 2, 3, 1, 10000, .25m), rows, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var picked = new GenerationStarterRequest(1, now.Revision, rows) { Cybernetics = Recipe(implants: 0) with { Architectures = [CyberArchitecture.Synchrony] }, Purchase = new(["clinica"], 100_000) }; var ready = await service.Prepare(campaign, gm, id, picked); Assert.True(ready.IsSuccess, ready.Error); return (id, picked, ready.Value!);
        }
        var thin = await Buying(1); Assert.Equal([null, "generation_purchase_unavailable"], thin.Preview.Candidates.Select(c => c.Purchase!.Problem)); var crowd = (await State()).Characters.Count;
        Assert.Equal("generation_purchase_unavailable", (await service.Confirm(campaign, gm, thin.Draft, new(Guid.NewGuid(), thin.Preview.Seal, thin.Selection))).Error); Assert.Equal(crowd, (await State()).Characters.Count);
        var full = await Buying(2); var commit = new GenerationStarterCommit(Guid.NewGuid(), full.Preview.Seal, full.Selection); Assert.Equal(2, (await State()).Economy!.Markets!.Single().Stock.Amount);
        var sold = await service.Confirm(campaign, gm, full.Draft, commit); Assert.True(sold.IsSuccess, sold.Error); await service.Confirm(campaign, gm, full.Draft, commit);
        var shelf = await State(); Assert.Equal(0, shelf.Economy!.Markets!.Single().Stock.Amount); Assert.Equal(crowd + 2, shelf.Characters.Count); Assert.Equal(full.Preview.Candidates.Select(c => c.Purchase!.Left), shelf.Economy.Wallets!.Select(w => w.Digital)); Assert.All(shelf.Assets!.Items!, i => Assert.Equal(0, i.Quantity));

        // Fluxo inteiro com acervo que muda no meio: a prévia guarda as revisões, e a confirmação dela é recusada depois da importação.
        QuickhackModel Hack(string id, string version, decimal charge) => new(id, version, id, 2, charge, CyberCost.Main, true, [new(QuickhackStepKind.DrainCharge, .2m)], "fixture", 1, "Texto", Verified: true);
        CampaignCommand Pack(CyberCatalog catalog) => new(default, 0, CampaignAction.Cybernetics, CyberChange: new(CyberAction.Import, "Fixture", Catalog: catalog));
        await Do(Pack(new([So("deck", CyberArchitecture.Intrusion, slots: new(2, 0, 0))], Quickhacks: [.. Enumerable.Range(0, 5).Select(i => Hack($"h{i}", "1", 10))])));
        async Task<(Guid Draft, GenerationStarterRequest Selection, GenerationStarterPreview Preview)> Ready()
        {
            var now = await State(); var id = Guid.NewGuid(); GenerationQuickReviewRow[] rows = [new(0, true, true, false, $"Hacker {id:N}")];
            Assert.True((await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, new(now.Revision, "7", 1, 3, 1, 10000, .25m), rows, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var picked = new GenerationStarterRequest(1, now.Revision, rows) { Cybernetics = Recipe() with { Architectures = [CyberArchitecture.Intrusion] } }; return (id, picked, (await service.Prepare(campaign, gm, id, picked)).Value!);
        }
        var stale = await Ready(); Assert.All(stale.Preview.Candidates.Single().Cybernetics!.Plan!.Quickhacks, h => Assert.Equal("1", h.Version));
        await Do(Pack(new(Quickhacks: [.. Enumerable.Range(0, 5).Select(i => Hack($"h{i}", "2", 90))]))); var count = (await State()).Characters.Count;
        Assert.False((await service.Confirm(campaign, gm, stale.Draft, new(Guid.NewGuid(), stale.Preview.Seal, stale.Selection))).IsSuccess); Assert.Equal(count, (await State()).Characters.Count);
        // Preparar de novo mostra as revisões atuais, e o corpo nasce com elas.
        var fresh = await Ready(); var shown = fresh.Preview.Candidates.Single().Cybernetics!.Plan!; Assert.All(shown.Quickhacks, h => Assert.Equal("2", h.Version));
        var born = await service.Confirm(campaign, gm, fresh.Draft, new(Guid.NewGuid(), fresh.Preview.Seal, fresh.Selection)); Assert.True(born.IsSuccess, born.Error);
        after = await State(); Assert.Equal(shown.Quickhacks.Select(h => new DefinitionPin(h.Id, h.Version)), CyberneticsRules.Body(after, after.Characters.Single(c => c.Name.StartsWith("Hacker", StringComparison.Ordinal)).Id)!.System.Quickhacks);
    }
}
