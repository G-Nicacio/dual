using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationEquipmentSetTests
{
    private sealed record Table(NpgsqlDataSource Db, CampaignStore Store, UserIdentity Gm, UserIdentity Other, Guid Campaign) : IAsyncDisposable
    {
        public GenerationEquipmentSets Sets => new(Store);
        public ValueTask DisposeAsync() => Db.DisposeAsync();
        public async Task<CampaignState> State(Guid? campaign = null) { await using var tx = await Store.Begin(campaign ?? Campaign, default); return tx.State; }
        // Tudo que existe na campanha: estado, eventos e cada revisão privada, na ordem.
        public async Task<string> Fingerprint(bool privateRows = true)
        {
            await using var query = Db.CreateCommand("""
                SELECT md5(coalesce((SELECT state::text FROM app_campaigns WHERE id=$1),'') || coalesce((SELECT string_agg(event::text,'' ORDER BY sequence) FROM campaign_events WHERE campaign_id=$1),'')
                    || CASE WHEN $2 THEN coalesce((SELECT string_agg(draft_id::text || revision || snapshot_hash || snapshot_json,'' ORDER BY draft_id,revision) FROM generation_draft_revisions WHERE campaign_id=$1),'') ELSE '' END)
                """);
            query.Parameters.AddWithValue(Campaign);
            query.Parameters.AddWithValue(privateRows);
            return (string)(await query.ExecuteScalarAsync())!;
        }
    }

    private static ItemModel Sword(string id, int rarity) => new(id, "1", id, ItemKind.Weapon, "Fixture", true, WeightKg: 3, MaximumIntegrity: 100, Rarity: rarity,
        Weapon: new("swords", [new(1, 6)], [AttributeKind.Strength], 1, 1));
    private static readonly ItemModel Shield = new("shield", "1", "Escudo", ItemKind.Shield, "Fixture", true, WeightKg: 4, MaximumIntegrity: 60, Defense: new("shield", 0, 2, 0, 0));
    private static readonly ItemModel Pack = new("pack", "1", "Consumível", ItemKind.Consumable, "Fixture", true, WeightKg: 1, MaximumIntegrity: 1);

    private static async Task<Table> Open()
    {
        var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var table = new Table(db, store, gm, await GenerationDraftPersistenceTests.User(db), await store.Create(gm.Id, Guid.NewGuid(), "Equipment fixture", default));
        var service = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        var imported = await service.Execute(table.Campaign, gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [Sword("common", 0), Sword("legendary", 4), Shield, Pack]), Reason: "Fixture")));
        Assert.True(imported.IsSuccess, imported.Error);
        var installed = await service.Execute(table.Campaign, gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        return table;
    }

    private static EquipmentSetItem Hand(string id) => new(id, "1", EquipmentPlacement.PrimaryHand);
    private static readonly EquipmentSetItem Carried = new("pack", "1", EquipmentPlacement.Carried, 3);
    private static ManualEquipmentChoice Choice(EquipmentSetItem item) => new(item.ModelId, item.Version, item.Placement, item.Quantity, item.Integrity);
    private static readonly EquipmentSetRecipe Patrol = new(true, [Hand("legendary"), Carried, Hand("common")], [new(4, 1), new(0, 20)]);

    private static async Task<EquipmentSetRequest> Request(Table table, Guid id, long expected, EquipmentSetRecipe recipe, string name = "Patrulha") =>
        new(id, expected, (await table.State()).Revision, name, recipe);
    private static async Task<EquipmentSetPin> Save(Table table, Guid id, long expected, EquipmentSetRecipe recipe, string name = "Patrulha")
    {
        var saved = await table.Sets.Save(table.Campaign, table.Gm, await Request(table, id, expected, recipe, name));
        Assert.True(saved.IsSuccess, saved.Error);
        return saved.Value!;
    }
    private static async Task<EquipmentSetView> Read(Table table, EquipmentSetPin pin) =>
        (await table.Sets.Read(table.Campaign, table.Gm, pin.SetId, pin.Revision, (await table.State()).Revision)).Value!;

    [PostgresFact]
    public async Task ASetKeepsEveryRevisionAndNeverTouchesTheCampaign()
    {
        await using var table = await Open();
        var before = await table.Fingerprint(false);
        var first = await Save(table, Guid.NewGuid(), 0, Patrol);
        var changed = Patrol with { RarityWeights = [new(0, 1), new(4, 0)] };
        var second = await Save(table, first.SetId, 1, changed, "Patrulha pobre");
        Assert.Equal(new EquipmentSetPin(first.SetId, 2), second);
        var old = await Read(table, first);
        Assert.Equal(("Patrulha", 1L, 2L, null), (old.Name, old.Revision, old.LatestRevision, old.Problem));
        // Ordem canônica: a mesma escolha noutra ordem não é uma versão nova.
        Assert.Equal([Carried, Hand("common"), Hand("legendary")], old.Recipe!.Items);
        Assert.Equal([new(0, 20), new(4, 1)], old.Recipe.RarityWeights!);
        Assert.Equal("equipment_set_unchanged", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, first.SetId, 2,
            changed with { Items = [.. Patrol.Items.Reverse()], RarityWeights = [new(4, 0), new(0, 1)] }, "Patrulha pobre"))).Error);
        Assert.Equal("stale_generation_draft_revision", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, first.SetId, 1, Patrol, "Outra"))).Error);
        // A chance de peça lendária viaja no conjunto, e o que foi salvo sem ela continua sem.
        Assert.Null(old.Recipe.Legendary);
        var rare = await Save(table, Guid.NewGuid(), 0, Patrol with { Legendary = new(.2m, 500) }, "Rara");
        Assert.Equal(new LegendaryEquipmentRecipe(.2m, 500), (await Read(table, rare)).Recipe!.Legendary);
        // Repetir depois de perder a resposta devolve a mesma versão.
        Assert.Equal(second, await Save(table, first.SetId, 1, changed, "Patrulha pobre"));
        Assert.Equal(before, await table.Fingerprint(false));
        Assert.Null((await table.State()).Assets!.Items);
        Assert.Empty((await table.State()).Characters);
    }

    [PostgresFact]
    public async Task EachLibraryOnlySeesItsOwnDocuments()
    {
        await using var table = await Open();
        var set = await Save(table, Guid.NewGuid(), 0, Patrol);
        var revision = (await table.State()).Revision;
        var templates = new GenerationTemplates(table.Store);
        var template = Guid.NewGuid();
        Assert.True((await templates.Save(table.Campaign, table.Gm, new(template, 0, revision, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, "Guarda", [],
            GenerationTemplates.Parts, new(2, 1, 10000, .25m, 0, [], [])))).IsSuccess);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(table.Store));
        var draft = Guid.NewGuid();
        Assert.True((await drafts.Save(table.Campaign, table.Gm, new(draft, 0, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion,
            new(revision, "42", 1, 2, 1, 10000, .25m), [new(0, true, true, false, "A")], Rules.SheetRules.MasteryBudgetVersion))).IsSuccess);
        var sets = (await table.Sets.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal((set.SetId, 0), (Assert.Single(sets.Items).SetId, sets.Unreadable));
        var library = (await templates.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal((template, 0), (Assert.Single(library.Items).TemplateId, library.Unreadable));
        var list = (await drafts.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal(draft, Assert.Single(list.Items).DraftId);
        // O mesmo ID não atravessa de uma família para outra.
        Assert.Equal("generation_draft_integrity_invalid", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, template, 1, Patrol))).Error);
        Assert.Equal("generation_draft_integrity_invalid", (await drafts.Read(table.Campaign, table.Gm, set.SetId)).Error);
    }

    [PostgresFact]
    public async Task OnlyTheMasterOfThisCampaignReadsOrSaves()
    {
        await using var table = await Open();
        var set = await Save(table, Guid.NewGuid(), 0, Patrol);
        var revision = (await table.State()).Revision;
        var foreign = await table.Store.Create(table.Gm.Id, Guid.NewGuid(), "Outra campanha", default);
        var before = await table.Fingerprint();
        Assert.Equal("not_found", (await table.Sets.List(table.Campaign, table.Other)).Error);
        Assert.Equal("not_found", (await table.Sets.Read(table.Campaign, table.Other, set.SetId, 1, revision)).Error);
        Assert.Equal("not_found", (await table.Sets.Save(table.Campaign, table.Other, await Request(table, set.SetId, 1, Patrol, "Invasor"))).Error);
        Assert.Equal("not_found", (await table.Sets.Read(foreign, table.Gm, set.SetId, 1, (await table.State(foreign)).Revision)).Error);
        Assert.Empty((await table.Sets.List(foreign, table.Gm)).Value!.Items);
        Assert.Equal(before, await table.Fingerprint());
    }

    [PostgresFact]
    public async Task ASetThatPreparationWouldRefuseIsNotSaved()
    {
        await using var table = await Open();
        var before = await table.Fingerprint();
        async Task Refused(string error, EquipmentSetRecipe recipe, string name = "Patrulha") =>
            Assert.Equal(error, (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, recipe, name))).Error);
        await Refused("generation_equipment_invalid_plan", new(false, []));
        await Refused("generation_equipment_invalid_plan", new(false, [Hand("common"), Hand("legendary")]));
        await Refused("generation_equipment_model_unavailable", new(false, [Hand("inventada")]));
        await Refused("generation_equipment_model_unavailable", new(false, [Hand("common") with { Version = "2" }]));
        await Refused("equipment_requires_individual_copy", new(false, [Hand("common") with { Quantity = 2 }]));
        await Refused("equipment_hands_occupied", new(false, [Hand("common"), Hand("legendary") with { Placement = EquipmentPlacement.SecondaryHand }, new("shield", "1", EquipmentPlacement.ShieldHand)]));
        await Refused("generation_equipment_rarity_weights_invalid", new(false, [Hand("common")], [new(0, 1)]));
        await Refused("generation_legendary_invalid", Patrol with { Legendary = new(0) });
        await Refused("generation_legendary_invalid", Patrol with { Assisted = false, RarityWeights = null, Legendary = new(1) });
        await Refused("generation_equipment_rarity_weight_missing", Patrol with { RarityWeights = [new(0, 1)] });
        foreach (var name in new[] { "", " Patrulha", "a\nb", new string('a', 81) })
            await Refused("invalid_equipment_set", Patrol, name);
        Assert.Equal(before, await table.Fingerprint());
        // Relíquia e dono não têm campo: o pedido é recusado, não aceito sem eles.
        foreach (var extra in new[] { "\"RelicId\":\"x\"", "\"Destroyed\":true", "\"OwnerCharacterId\":\"x\"" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<EquipmentSetRecipe>($$"""{"Assisted":false,"Items":[{"ModelId":"common","Version":"1","Placement":1,{{extra}}}]}"""));
    }

    // Mesmas opções da API: campo desconhecido recusa por configuração, campo ausente recusa pelo próprio contrato.
    [Fact]
    public void AMissingFieldIsRefusedAndAWrittenZeroIsKept()
    {
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };
        const string Item = """{"modelId":"common","version":"1","placement":1}""";
        var set = Guid.NewGuid();
        string Request(string recipe) => $$"""{"setId":"{{set}}","expectedSetRevision":0,"expectedCampaignRevision":0,"name":"Patrulha","recipe":{{recipe}}}""";
        var whole = Request($$"""{"assisted":true,"items":[{{Item}}],"rarityWeights":[{"rarity":0,"weight":0}]}""");
        var read = JsonSerializer.Deserialize<EquipmentSetRequest>(whole, web)!;
        Assert.Equal((true, EquipmentPlacement.PrimaryHand, 1, new EquipmentRarityWeight(0, 0)), (read.Recipe.Assisted, read.Recipe.Items[0].Placement, read.Recipe.Items[0].Quantity, read.Recipe.RarityWeights![0]));
        foreach (var field in new[] { "\"rarity\":0,", ",\"weight\":0", "\"assisted\":true,", ",\"placement\":1", ",\"version\":\"1\"", "\"modelId\":\"common\",", "\"expectedSetRevision\":0,", "\"expectedCampaignRevision\":0,", "\"name\":\"Patrulha\",", $"\"setId\":\"{set}\"," })
        {
            Assert.Contains(field, whole);
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<EquipmentSetRequest>(whole.Replace(field, ""), web));
        }
        // A preparação usa o mesmo tipo de peso; o resto do contrato antigo dela não mudou.
        const string Prepare = """{"expectedDraftRevision":1,"expectedCampaignRevision":1,"review":[],"equipment":[{"modelId":"pack","version":"1"}],"assistedEquipment":true,"assistedRarityWeights":[{"rarity":4,"weight":0}]}""";
        var prepared = JsonSerializer.Deserialize<GenerationStarterRequest>(Prepare, web)!;
        Assert.Equal((EquipmentPlacement.Carried, 0), (prepared.Equipment![0].Placement, prepared.AssistedRarityWeights![0].Weight));
        foreach (var field in new[] { "\"rarity\":4,", ",\"weight\":0" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationStarterRequest>(Prepare.Replace(field, ""), web));
    }

    [PostgresFact]
    public async Task DamagedOrOrphanedContentIsShownWithItsReasonAndBlocksOverwriting()
    {
        await using var table = await Open();
        var broken = await Save(table, Guid.NewGuid(), 0, Patrol, "Quebrado");
        var orphan = await Save(table, Guid.NewGuid(), 0, Patrol, "Sem modelo");
        var whole = await Save(table, Guid.NewGuid(), 0, Patrol, "Inteiro");
        await using (var read = table.Db.CreateCommand("SELECT snapshot_json FROM generation_draft_revisions WHERE campaign_id=$1 AND draft_id=$2"))
        {
            read.Parameters.AddWithValue(table.Campaign);
            read.Parameters.AddWithValue(orphan.SetId);
            var json = (string)(await read.ExecuteScalarAsync())!;
            await Force(table, orphan.SetId, json.Replace("\"legendary\"", "\"sumiu\""));
            foreach (var damaged in new[] { "{}", json.Replace("\"Assisted\":true,", ""), json.Replace("\"Version\":\"1\",", ""), json.Replace("\"Recipe\":{", "\"Recipe\":{\"Relic\":1,"), json.Replace("generation-equipment-set-v1", "outro") })
            {
                Assert.NotEqual(json, damaged);
                await Force(table, broken.SetId, damaged);
                var items = (await table.Sets.List(table.Campaign, table.Gm)).Value!.Items.ToDictionary(item => item.SetId);
                Assert.Equal(3, items.Count);
                Assert.Equal((null, null, "equipment_set_unreadable"), (items[broken.SetId].Name, items[broken.SetId].Recipe, items[broken.SetId].Problem));
                Assert.Equal(("Sem modelo", "generation_equipment_model_unavailable"), (items[orphan.SetId].Name, items[orphan.SetId].Problem));
                Assert.Contains(items[orphan.SetId].Recipe!.Items, item => item.ModelId == "sumiu");
                Assert.Null(items[whole.SetId].Problem);
                Assert.Equal("equipment_set_unreadable", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, broken.SetId, 1, Patrol))).Error);
            }
        }
    }

    // D09-091: a integridade digitada vai do conjunto à cópia de cada NPC. Sem ela, pedido, conjunto e ficha são os de antes.
    [PostgresFact]
    public async Task TypedIntegrityReachesEveryCopyAndItsAbsenceChangesNothing()
    {
        await using var table = await Open();
        EquipmentSetItem worn = Hand("legendary") with { Integrity = 12.5m }, pack = Carried with { Integrity = 1 };
        var set = await Read(table, await Save(table, Guid.NewGuid(), 0, new(false, [worn, pack])));
        Assert.Equal([pack, worn], set.Recipe!.Items);
        Assert.Equal((2L, null), ((await Save(table, set.SetId, 1, new(false, [Hand("legendary"), pack]))).Revision, (await Read(table, new(set.SetId, 2))).Recipe!.Items[1].Integrity));
        foreach (var wrong in new[] { 0m, -1m, Sword("legendary", 4).MaximumIntegrity + .5m, decimal.MaxValue, .1234567890123456m })
            Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, (await table.Sets.Save(table.Campaign, table.Gm,
                await Request(table, Guid.NewGuid(), 0, new(false, [worn with { Integrity = wrong }])))).Error);
        var state = await table.State();
        var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "Gasto"), new(1, true, true, false, "Também")];
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 2, 2, 1, 10000, .25m), review, Rules.SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var service = new GenerationStarterConfirmation(table.Store, TimeProvider.System);
        var whole = new GenerationStarterRequest(1, state.Revision, review, [Choice(Hand("legendary")), Choice(Carried)]);
        var plain = (await service.Prepare(table.Campaign, table.Gm, draft, whole)).Value!;
        Assert.DoesNotContain("Integrity\":null", JsonSerializer.Serialize(whole));
        Assert.DoesNotContain("MaximumIntegrity", JsonSerializer.Serialize(plain));
        var request = whole with { Equipment = [.. set.Recipe.Items.Select(Choice)] };
        Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, (await service.Prepare(table.Campaign, table.Gm, draft, request with { Equipment = [Choice(worn with { Integrity = 0 })] })).Error);
        var preview = (await service.Prepare(table.Campaign, table.Gm, draft, request)).Value!;
        Assert.NotEqual(plain.Seal, preview.Seal);
        // Nada além da integridade muda na ficha.
        Assert.Equal(plain.Candidates.Select(row => (row.Hp, row.Energy, row.Equipment!.WeightKg, row.Equipment.TotalPrice)), preview.Candidates.Select(row => (row.Hp, row.Energy, row.Equipment!.WeightKg, row.Equipment.TotalPrice)));
        Assert.False((await service.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), preview.Seal, whole))).IsSuccess);
        var confirmed = await service.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), preview.Seal, request));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var items = (await table.State()).Assets!.Items!;
        var swords = items.Where(item => item.ModelId == "legendary").ToArray();
        Assert.Equal(2, swords.Select(item => item.OwnerCharacterId).Distinct().Count());
        Assert.All(swords, item => Assert.Equal((12.5m, false), (item.Integrity, item.Destroyed)));
        Assert.All(swords, item => Assert.Contains(item.History!, line => line.StartsWith($"Integridade inicial 12.5 de {Sword("legendary", 4).MaximumIntegrity}, digitada pelo mestre", StringComparison.Ordinal)));
        // Uma peça na máxima não ganha anotação de desgaste, mesmo com o número digitado.
        Assert.All(items.Where(item => item.ModelId == "pack"), item => Assert.Single(item.History!));
    }

    private static async Task Force(Table table, Guid set, string json)
    {
        await using var query = table.Db.CreateCommand("UPDATE generation_draft_revisions SET snapshot_json=$3,snapshot_hash=$4 WHERE campaign_id=$1 AND draft_id=$2");
        query.Parameters.AddWithValue(table.Campaign);
        query.Parameters.AddWithValue(set);
        query.Parameters.AddWithValue(json);
        query.Parameters.AddWithValue(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))));
        Assert.Equal(1, await query.ExecuteNonQueryAsync());
    }

    // O caminho inteiro: conjunto lido, preparado, confirmado e repetido. Uma versão nova do conjunto não muda quem já existe.
    [PostgresFact]
    public async Task PreparationAndConfirmationReplayTheWeightsAndLaterRevisionsLeaveNpcsAlone()
    {
        await using var table = await Open();
        var set = await Read(table, await Save(table, Guid.NewGuid(), 0, Patrol));
        var state = await table.State();
        var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 6).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 6, 2, 1, 10000, .25m), review, Rules.SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var service = new GenerationStarterConfirmation(table.Store, TimeProvider.System);
        var request = new GenerationStarterRequest(1, state.Revision, review, [.. set.Recipe!.Items.Select(Choice)], set.Recipe.Assisted, AssistedRarityWeights: set.Recipe.RarityWeights);
        async Task<GenerationStarterPreview> Prepare(GenerationStarterRequest input)
        {
            var result = await service.Prepare(table.Campaign, table.Gm, draft, input);
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var preview = await Prepare(request);
        Assert.All(preview.Candidates, row => Assert.Equal(3, row.Equipment!.Chances!.Length));
        // Os pesos chegam ao sorteio: comum zerada e lendária no máximo, ninguém sai com a comum.
        Assert.All((await Prepare(request with { AssistedRarityWeights = [new(0, 0), new(4, 1_000_000)] })).Candidates,
            row => Assert.Equal(["legendary", "pack"], row.Equipment!.Items.Select(item => item.ModelId).Order()));
        Assert.Equal(preview.Seal, (await Prepare(request with { AssistedRarityWeights = [new(4, 1), new(0, 20)] })).Seal);
        // Trocar só os pesos muda o selo, mesmo que sorteio e chances fiquem iguais: o que foi revisado inclui a receita.
        Assert.NotEqual(preview.Seal, (await Prepare(request with { AssistedRarityWeights = [new(0, 40), new(4, 2)] })).Seal);
        Assert.NotEqual(preview.Seal, (await Prepare(request with { AssistedRarityWeights = [new(0, 20), new(4, 1), new(2, 5)] })).Seal);
        Assert.Null((await Prepare(request with { AssistedRarityWeights = null })).Candidates[0].Equipment!.Chances);
        Assert.Equal("generation_equipment_rarity_weights_invalid", (await service.Prepare(table.Campaign, table.Gm, draft, request with { AssistedEquipment = false, Equipment = [Choice(Hand("common"))] })).Error);
        Assert.Equal("not_found", (await service.Prepare(table.Campaign, table.Other, draft, request)).Error);
        var commit = new GenerationStarterCommit(Guid.NewGuid(), preview.Seal, request);
        var swapped = await service.Confirm(table.Campaign, table.Gm, draft, commit with { Selection = request with { AssistedRarityWeights = [new(0, 0), new(4, 1)] } });
        Assert.False(swapped.IsSuccess);
        Assert.Empty((await table.State()).Characters);
        var confirmed = await service.Confirm(table.Campaign, table.Gm, draft, commit);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var after = await table.State();
        var items = after.Assets!.Items!;
        foreach (var row in preview.Candidates)
        {
            var owner = after.Characters.Single(character => character.Name == row.Name).Id;
            Assert.Equal(row.Equipment!.Items.Select(item => (item.ModelId, item.Version, item.Integrity, item.Quantity)).Order(),
                items.Where(item => item.OwnerCharacterId == owner).Select(item => (item.ModelId, item.ModelVersion, item.Integrity, item.Quantity)).Order());
        }
        // Cópias próprias, uma por pessoa.
        Assert.Equal(items.Length, items.Select(item => item.Id).Distinct().Count());
        Assert.Equal(JsonSerializer.Serialize(confirmed.Value), JsonSerializer.Serialize((await service.Confirm(table.Campaign, table.Gm, draft, commit)).Value));
        var world = await table.Fingerprint(false);
        await Save(table, set.SetId, 1, new(false, [Hand("common")]));
        Assert.Equal(world, await table.Fingerprint(false));
        // O jogador não vê o conjunto, os pesos nem as chances.
        Assert.DoesNotContain("arityWeight", JsonSerializer.Serialize(AccessPolicy.Project(after, table.Other.Id)));
    }
}
