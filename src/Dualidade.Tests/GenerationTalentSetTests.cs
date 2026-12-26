using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;
using static Dualidade.Rules.Generation.CandidateTalentPreference;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationTalentSetTests
{
    private sealed record Table(NpgsqlDataSource Db, CampaignStore Store, CampaignService Service, UserIdentity Gm, UserIdentity Other, Guid Campaign) : IAsyncDisposable
    {
        public GenerationTalentSets Sets => new(Store);
        public ValueTask DisposeAsync() => Db.DisposeAsync();
        public async Task<CampaignState> State(Guid? campaign = null) { await using var tx = await Store.Begin(campaign ?? Campaign, default); return tx.State; }
        public async Task Do(CampaignAction action, string? talent = null)
        {
            var state = await State();
            var pin = talent is null ? null : new DefinitionPin(talent, state.TalentCatalog!.Single(item => item.Id == talent).Version);
            var done = await Service.Execute(Campaign, Gm, new(Guid.NewGuid(), state.Revision, action, TalentPin: pin, Reason: "Fixture"));
            Assert.True(done.IsSuccess, done.Error);
        }
        // Estado, eventos e, se pedido, cada revisão privada.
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
        public async Task<string> Snapshot(Guid set)
        {
            await using var read = Db.CreateCommand("SELECT snapshot_json FROM generation_draft_revisions WHERE campaign_id=$1 AND draft_id=$2 AND revision=1");
            read.Parameters.AddWithValue(Campaign);
            read.Parameters.AddWithValue(set);
            return (string)(await read.ExecuteScalarAsync())!;
        }
    }

    private static async Task<Table> Open()
    {
        var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var table = new Table(db, store, new(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System), gm, await GenerationDraftPersistenceTests.User(db),
            await store.Create(gm.Id, Guid.NewGuid(), "Talent fixture", default));
        await table.Do(CampaignAction.InstallReviewedStarterTalents);
        return table;
    }

    private static readonly string[] Ids = ["DF01", "DF16", "MB01", "MT17"];
    private static readonly StarterTalentPreference[] Guard = [new(Ids[3], Required), new(Ids[0], Favored, 7), new(Ids[1], Disfavored, 1000), new(Ids[2], Excluded)];

    private static async Task<TalentSetRequest> Request(Table table, Guid id, long expected, StarterTalentPreference[] wanted, string name = "Guarda") =>
        new(id, expected, (await table.State()).Revision, name, new(wanted));
    private static async Task<TalentSetPin> Save(Table table, Guid id, long expected, StarterTalentPreference[] wanted, string name = "Guarda")
    {
        var saved = await table.Sets.Save(table.Campaign, table.Gm, await Request(table, id, expected, wanted, name));
        Assert.True(saved.IsSuccess, saved.Error);
        return saved.Value!;
    }
    private static async Task<TalentSetView> Read(Table table, TalentSetPin pin) =>
        (await table.Sets.Read(table.Campaign, table.Gm, pin.SetId, pin.Revision, (await table.State()).Revision)).Value!;

    [PostgresFact]
    public async Task ASetKeepsEveryRevisionAndNeverTouchesTheCampaign()
    {
        await using var table = await Open();
        var before = await table.Fingerprint(false);
        var first = await Save(table, Guid.NewGuid(), 0, Guard);
        StarterTalentPreference[] changed = [Guard[1] with { Factor = 8 }, Guard[2]];
        var second = await Save(table, first.SetId, 1, changed, "Guarda leve");
        Assert.Equal(new TalentSetPin(first.SetId, 2), second);
        var old = await Read(table, first);
        Assert.Equal(("Guarda", 1L, 2L, null), (old.Name, old.Revision, old.LatestRevision, old.Problem));
        // Ordem canônica: a mesma escolha noutra ordem não é uma versão nova.
        Assert.Equal([Guard[1], Guard[2], Guard[3], Guard[0]], old.Recipe!.Preferences);
        Assert.Equal("talent_set_unchanged", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, first.SetId, 2, [.. changed.Reverse()], "Guarda leve"))).Error);
        Assert.Equal("stale_generation_draft_revision", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, first.SetId, 1, Guard, "Outra"))).Error);
        // Repetir depois de perder a resposta devolve a mesma versão.
        Assert.Equal(second, await Save(table, first.SetId, 1, changed, "Guarda leve"));
        Assert.Equal(before, await table.Fingerprint(false));
    }

    [PostgresFact]
    public async Task EachLibraryOnlySeesItsOwnDocuments()
    {
        await using var table = await Open();
        var set = await Save(table, Guid.NewGuid(), 0, Guard);
        var revision = (await table.State()).Revision;
        var templates = new GenerationTemplates(table.Store);
        var template = Guid.NewGuid();
        Assert.True((await templates.Save(table.Campaign, table.Gm, new(template, 0, revision, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, "Guarda", [],
            GenerationTemplates.Parts, new(2, 1, 10000, .25m, 0, [], [])))).IsSuccess);
        var sets = (await table.Sets.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal((set.SetId, 0), (Assert.Single(sets.Items).SetId, sets.Unreadable));
        Assert.Equal(template, Assert.Single((await templates.List(table.Campaign, table.Gm)).Value!.Items).TemplateId);
        var equipment = (await new GenerationEquipmentSets(table.Store).List(table.Campaign, table.Gm)).Value!;
        Assert.Equal((0, 0), (equipment.Items.Length, equipment.Unreadable));
        // Nem na lista de rascunhos, onde ocuparia lugar na página: com dois conjuntos e página de um, não há próxima.
        await Save(table, Guid.NewGuid(), 0, Guard, "Segundo");
        var drafts = (await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).List(table.Campaign, table.Gm, limit: 1)).Value!;
        Assert.Equal((0, null), (drafts.Items.Length, drafts.Next));
        Assert.Equal("generation_draft_integrity_invalid", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, template, 1, Guard))).Error);
    }

    [PostgresFact]
    public async Task OnlyTheMasterOfThisCampaignReadsOrSaves()
    {
        await using var table = await Open();
        var set = await Save(table, Guid.NewGuid(), 0, Guard);
        var revision = (await table.State()).Revision;
        var foreign = await table.Store.Create(table.Gm.Id, Guid.NewGuid(), "Outra campanha", default);
        var before = await table.Fingerprint();
        Assert.Equal("not_found", (await table.Sets.List(table.Campaign, table.Other)).Error);
        Assert.Equal("not_found", (await table.Sets.Read(table.Campaign, table.Other, set.SetId, 1, revision)).Error);
        Assert.Equal("not_found", (await table.Sets.Save(table.Campaign, table.Other, await Request(table, set.SetId, 1, Guard, "Invasor"))).Error);
        Assert.Equal("not_found", (await table.Sets.Read(foreign, table.Gm, set.SetId, 1, (await table.State(foreign)).Revision)).Error);
        Assert.Empty((await table.Sets.List(foreign, table.Gm)).Value!.Items);
        Assert.Equal(before, await table.Fingerprint());
    }

    [PostgresFact]
    public async Task PreferencesThatPreparationWouldRefuseAreNotSaved()
    {
        await using var table = await Open();
        var before = await table.Fingerprint();
        async Task Refused(string error, StarterTalentPreference[] wanted, string name = "Guarda") =>
            Assert.Equal(error, (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, wanted, name))).Error);
        foreach (var wrong in new StarterTalentPreference[][] { [], [new("inventado", Required)], [new(Ids[0], Neutral)], [new(Ids[0], Favored)], [new(Ids[0], Favored, 1)],
            [new(Ids[0], Disfavored, 1001)], [new(Ids[0], Required, 2)], [new(Ids[0], Required), new(Ids[0], Excluded)], [null!] })
            await Refused(StarterTalentPreferences.Invalid, wrong);
        foreach (var name in new[] { "", " Guarda", "a\nb", new string('a', 81) })
            await Refused("invalid_talent_set", Guard, name);
        Assert.Equal(before, await table.Fingerprint());
        await table.Do(CampaignAction.RevokeTalentExecutor, Ids[0]);
        await Refused(StarterTalentPreferences.Withheld, Guard);
    }

    [Fact]
    public void AMissingOrUnknownFieldIsRefused()
    {
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };
        var whole = $$$"""{"setId":"{{{Guid.NewGuid()}}}","expectedSetRevision":0,"expectedCampaignRevision":0,"name":"Guarda","recipe":{"preferences":[{"id":"A","mode":2,"factor":3}]}}""";
        Assert.Equal(new StarterTalentPreference("A", Favored, 3), Assert.Single(JsonSerializer.Deserialize<TalentSetRequest>(whole, web)!.Recipe.Preferences));
        foreach (var (field, replacement) in new[] { ("\"id\":\"A\",", ""), ("\"mode\":2,", ""), ("\"expectedSetRevision\":0,", ""), ("\"expectedCampaignRevision\":0,", ""), ("\"name\":\"Guarda\",", ""),
            ("\"preferences\":[{\"id\":\"A\",\"mode\":2,\"factor\":3}]", ""), ("\"preferences\":", "\"seed\":1,\"preferences\":"), ("\"factor\":3", "\"chance\":3") })
        {
            Assert.Contains(field, whole);
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TalentSetRequest>(whole.Replace(field, replacement), web));
        }
    }

    // Autorização retirada depois de guardar: as preferências continuam à vista, com o motivo, e voltam a valer se ela voltar.
    [PostgresFact]
    public async Task AWithdrawnTalentKeepsTheSetVisibleWithItsReason()
    {
        await using var table = await Open();
        var pin = await Save(table, Guid.NewGuid(), 0, Guard);
        await table.Do(CampaignAction.RevokeTalentExecutor, Ids[1]);
        var blocked = await Read(table, pin);
        Assert.Equal((StarterTalentPreferences.Withheld, 4), (blocked.Problem, blocked.Recipe!.Preferences.Length));
        Assert.Equal(blocked.Problem, Assert.Single((await table.Sets.List(table.Campaign, table.Gm)).Value!.Items).Problem);
        await table.Do(CampaignAction.AuthorizeTalentExecutor, Ids[1]);
        Assert.Null((await Read(table, pin)).Problem);
    }

    [PostgresFact]
    public async Task DamagedContentIsShownAsUnreadableAndBlocksOverwriting()
    {
        await using var table = await Open();
        var broken = await Save(table, Guid.NewGuid(), 0, Guard, "Quebrado");
        var whole = await Save(table, Guid.NewGuid(), 0, Guard, "Inteiro");
        var json = await table.Snapshot(broken.SetId);
        foreach (var damaged in new[] { "{}", json.Replace("\"Factor\":7", "\"Factor\":1"), json.Replace(",\"Factor\":7", ""), json.Replace("\"Recipe\":{", "\"Recipe\":{\"Seed\":1,"),
            json.Replace("generation-talent-set-v1", "generation-equipment-set-v1"), json.Replace("\"Quebrado\"", "\" \""), json.Replace($"\"{Ids[1]}\"", $"\"{Ids[0]}\"") })
        {
            Assert.NotEqual(json, damaged);
            await using (var query = table.Db.CreateCommand("UPDATE generation_draft_revisions SET snapshot_json=$3,snapshot_hash=$4 WHERE campaign_id=$1 AND draft_id=$2"))
            {
                query.Parameters.AddWithValue(table.Campaign);
                query.Parameters.AddWithValue(broken.SetId);
                query.Parameters.AddWithValue(damaged);
                query.Parameters.AddWithValue(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(damaged))));
                Assert.Equal(1, await query.ExecuteNonQueryAsync());
            }
            var items = (await table.Sets.List(table.Campaign, table.Gm)).Value!.Items.ToDictionary(item => item.SetId);
            Assert.Equal((null, null, "talent_set_unreadable"), (items[broken.SetId].Name, items[broken.SetId].Recipe, items[broken.SetId].Problem));
            Assert.Null(items[whole.SetId].Problem);
            Assert.Equal("talent_set_unreadable", (await table.Sets.Save(table.Campaign, table.Gm, await Request(table, broken.SetId, 1, Guard))).Error);
        }
    }

    // Usar o conjunto é o mesmo que digitar as preferências: mesma prévia, mesmo selo. Uma versão nova depois não muda nada.
    [PostgresFact]
    public async Task ASetPreparesExactlyWhatTheTypedPreferencesWould()
    {
        await using var table = await Open();
        var pin = await Save(table, Guid.NewGuid(), 0, Guard);
        var state = await table.State();
        var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 3, 2, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var service = new GenerationStarterConfirmation(table.Store, TimeProvider.System);
        async Task<string> Prepare(StarterTalentPreference[] wanted)
        {
            var preview = await service.Prepare(table.Campaign, table.Gm, draft, new(1, state.Revision, review, TalentPreferences: wanted));
            Assert.True(preview.IsSuccess, preview.Error);
            Assert.All(preview.Value!.Candidates, row => Assert.Contains(row.Talents, item => item.Id == Ids[3]));
            return JsonSerializer.Serialize(preview.Value);
        }
        var typed = await Prepare(Guard);
        Assert.Equal(typed, await Prepare((await Read(table, pin)).Recipe!.Preferences));
        await Save(table, pin.SetId, 1, [new(Ids[3], Required)]);
        Assert.Equal(typed, await Prepare((await Read(table, pin)).Recipe!.Preferences));
    }
}
