using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationTemplateLibraryTests
{
    private sealed record Table(NpgsqlDataSource Db, CampaignStore Store, UserIdentity Gm, UserIdentity Other, Guid Campaign) : IAsyncDisposable
    {
        public GenerationTemplates Library => new(Store);
        public ValueTask DisposeAsync() => Db.DisposeAsync();
        public async Task<CampaignState> State(Guid? campaign = null) { await using var tx = await Store.Begin(campaign ?? Campaign, default); return tx.State; }
        public async Task<long> Rows() => (long)(await Scalar("SELECT count(*) FROM generation_draft_revisions WHERE campaign_id=$1"))!;
        // Impressão digital de tudo que existe na campanha: estado, eventos e cada revisão privada, na ordem.
        public async Task<string> Fingerprint() => (string)(await Scalar("""
            SELECT md5(coalesce((SELECT state::text FROM app_campaigns WHERE id=$1),'') || coalesce((SELECT string_agg(event::text,'' ORDER BY sequence) FROM campaign_events WHERE campaign_id=$1),'')
                || coalesce((SELECT string_agg(draft_id::text || revision || snapshot_hash || snapshot_json,'' ORDER BY draft_id,revision) FROM generation_draft_revisions WHERE campaign_id=$1),''))
            """))!;
        private async Task<object?> Scalar(string sql) { await using var query = Db.CreateCommand(sql); query.Parameters.AddWithValue(Campaign); return await query.ExecuteScalarAsync(); }
    }

    private static async Task<Table> Open()
    {
        var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        return new(db, store, gm, await GenerationDraftPersistenceTests.User(db), await store.Create(gm.Id, Guid.NewGuid(), "Template fixture", default));
    }

    private static readonly GenerationTemplateRecipe Base = new(2, 1, 10000, .25m, 0, [], []);

    private static async Task<GenerationTemplateRequest> Request(Table table, Guid id, long expected, GenerationTemplateRecipe recipe,
        GenerationTemplatePin[]? parents = null, string[]? own = null, string name = "Guarda") =>
        new(id, expected, (await table.State()).Revision, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, name,
            parents ?? [], own ?? GenerationTemplates.Parts, recipe);

    private static async Task<GenerationTemplatePin> Save(Table table, Guid id, long expected, GenerationTemplateRecipe recipe,
        GenerationTemplatePin[]? parents = null, string[]? own = null, string name = "Guarda")
    {
        var saved = await table.Library.Save(table.Campaign, table.Gm, await Request(table, id, expected, recipe, parents, own, name));
        Assert.True(saved.IsSuccess, saved.Error);
        Assert.Equal(new(id, expected + 1), saved.Value);
        return saved.Value!;
    }

    private static async Task<GenerationTemplateView> Read(Table table, GenerationTemplatePin pin)
    {
        // Loja nova a cada leitura: nada fica em memória entre gravar e ler.
        var read = await new GenerationTemplates(new CampaignStore(table.Db)).Read(table.Campaign, table.Gm, pin.TemplateId, pin.Revision, (await table.State()).Revision);
        Assert.True(read.IsSuccess, read.Error);
        return read.Value!;
    }

    private static string Text<T>(T value) => JsonSerializer.Serialize(value);

    [PostgresFact]
    public async Task EveryFieldOfTheRecipeSurvivesTheDatabaseAndTheResolvedRecipeGeneratesTheSamePeople()
    {
        await using var table = await Open();
        var recipe = new GenerationTemplateRecipe(3, 1.50m, 12000.0m, .30m, 0, [], [], ["stealth", "athletics"], ["polearms"],
            new([new(2, 1), new(.5m, 3)], new(500, 1500)),
            new([new(AttributeKind.Speed, Maximum: 30), new(AttributeKind.Strength, Minimum: 12, Weight: 3)], [new("medicine", Excluded: true)]),
            [new(4, 1), new(2, 5)], "hybrid-demonic-unawareness",
            Optimization: new(80, 40, true, new(2, 1, 0, 1, 3), AttributeKind.Precision, "bows"));
        var pin = await Save(table, Guid.NewGuid(), 0, recipe);
        var view = await Read(table, pin);
        Assert.Null(view.Problem);
        Assert.Equal(GenerationTemplates.Parts, view.Own);
        Assert.All(view.Sources!.Values, source => Assert.Equal(pin, source));
        var expected = recipe with
        {
            Potential = 1.5m,
            EnergyStock = 12000m,
            Variability = .3m,
            SkillPriorities = ["athletics", "stealth"],
            Genetics = new([new(.5m, 3), new(2, 1)], new(500, 1500)),
            Limits = new([new(AttributeKind.Strength, Minimum: 12, Weight: 3), new(AttributeKind.Speed, Maximum: 30)], [new("medicine", Excluded: true)]),
            LevelChoices = [new(2, 5), new(4, 1)]
        };
        Assert.Equal(Text(expected), Text(view.Recipe));
        var state = await table.State();
        GenerationQuickResult People(GenerationTemplateRecipe from)
        {
            var built = GenerationQuickPreview.Build(state, table.Gm.Id, new(state.Revision, "77", 6, from.Level, from.Potential, from.EnergyStock, from.Variability,
                from.Specialization, from.Primary, from.Secondary, null, from.SkillPriorities, from.MasteryPriorities, from.Genetics, from.OriginPreset,
                Limits: from.Limits, LevelChoices: from.LevelChoices, Optimization: from.Optimization));
            Assert.True(built.IsSuccess, built.Error);
            return built.Value!;
        }
        Assert.Equal(Text(People(recipe).Candidates), Text(People(view.Recipe!).Candidates));
        // Especialização não convive com peso próprio, então tem a própria volta pelo banco.
        var special = recipe with { Specialization = 75, Primary = [AttributeKind.Speed, AttributeKind.Strength], Secondary = [AttributeKind.Precision, AttributeKind.Constitution], Limits = null };
        var other = (await Read(table, await Save(table, Guid.NewGuid(), 0, special))).Recipe!;
        // A variabilidade por categoria viaja na mesma parte da geral, e um template antigo continua sem ela.
        Assert.Null(view.Recipe!.VariabilityOverrides);
        var varied = (await Read(table, await Save(table, Guid.NewGuid(), 0, recipe with { VariabilityOverrides = new(Skills: .50m, Masteries: 0) }))).Recipe!;
        Assert.Equal(Text(expected with { VariabilityOverrides = new(Skills: .5m, Masteries: 0) }), Text(varied));
        Assert.Equal(new GenerationQuickVariability(), (await Read(table, await Save(table, Guid.NewGuid(), 0, recipe with { VariabilityOverrides = new() }))).Recipe!.VariabilityOverrides);
        // A chance da especialização extrema viaja na parte da especialização, com ou sem ela.
        Assert.Null(view.Recipe!.ExtremeChance);
        var rare = (await Read(table, await Save(table, Guid.NewGuid(), 0, recipe with { ExtremeChance = .50m }))).Recipe!;
        Assert.Equal(Text(expected with { ExtremeChance = .5m }), Text(rare));
        Assert.Equal((75, "1,0", "3,2"), (other.Specialization, string.Join(',', other.Primary.Select(k => (int)k)), string.Join(',', other.Secondary.Select(k => (int)k))));
    }

    // D09-160 e Q09-14: publicar a versão 2 não muda a 1, nem ficha, rascunho ou filho que já existiam.
    [PostgresFact]
    public async Task PublishingANewRevisionNeverReachesOldRevisionsChildrenDraftsOrCharacters()
    {
        await using var table = await Open();
        var commands = new CampaignService(table.Store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(table.Campaign, table.Gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.CreateCharacter, Name: "Veterano"))).IsSuccess);
        var parent = await Save(table, Guid.NewGuid(), 0, Base);
        var child = await Save(table, Guid.NewGuid(), 0, Base with { Variability = .5m }, [parent], ["variability"], "Guarda instável");
        var state = await table.State();
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A")];
        var draft = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(Guid.NewGuid(), 0,
            GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "9", 1, 2, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
        Assert.True(draft.IsSuccess, draft.Error);
        var before = (Parent: Text(await Read(table, parent)), Child: Text(await Read(table, child)), State: Text(state), Draft: Text(draft.Value));
        var rows = await table.Rows();

        var second = await Save(table, parent.TemplateId, 1, Base with { Level = 4 }, name: "Guarda de elite");
        Assert.Equal(rows + 1, await table.Rows());
        Assert.Equal(before.State, Text(await table.State()));
        Assert.Equal(before.Draft, Text((await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Read(table.Campaign, table.Gm, draft.Value!.DraftId)).Value));
        var first = await Read(table, parent);
        Assert.Equal((2L, 2, "Guarda"), (first.LatestRevision, first.Recipe!.Level, first.Name));
        Assert.Equal(before.Parent, Text(first with { LatestRevision = 1 }));
        var kept = await Read(table, child);
        Assert.Equal((1L, 2L, 2), (kept.Parents.Single().Revision, kept.Parents.Single().LatestRevision, kept.Recipe!.Level));
        Assert.Equal(before.Child, Text(kept with { Parents = [kept.Parents[0] with { LatestRevision = 1 }] }));

        // Só uma revisão nova do filho, pedida pelo mestre, passa a citar a versão 2.
        var updated = await Save(table, child.TemplateId, 1, Base with { Level = 4, Variability = .5m }, [second], ["variability"], "Guarda instável");
        var moved = await Read(table, updated);
        Assert.Equal((4, .5m), (moved.Recipe!.Level, moved.Recipe.Variability));
        Assert.Equal((second, updated), (moved.Sources!["level"], moved.Sources["variability"]));
        Assert.Equal(2, (await Read(table, child)).Recipe!.Level);
    }

    [PostgresFact]
    public async Task ParentsThatDisagreeNeedAnExplicitChoiceAndInheritedValuesAreNeverSwappedSilently()
    {
        await using var table = await Open();
        var root = await Save(table, Guid.NewGuid(), 0, Base, name: "Raiz");
        var left = await Save(table, Guid.NewGuid(), 0, Base with { Level = 3 }, [root], ["level"], "Esquerda");
        var right = await Save(table, Guid.NewGuid(), 0, Base with { Level = 4, Potential = 2 }, [root], ["level", "potential"], "Direita");
        var id = Guid.NewGuid();
        var before = await table.Fingerprint();
        async Task Refused(string error, GenerationTemplateRequest request) =>
            Assert.Equal(error, (await table.Library.Save(table.Campaign, table.Gm, request)).Error);
        await Refused("template_inheritance_conflict", await Request(table, id, 0, Base with { Level = 3, Potential = 2 }, [left, right], ["potential"]));
        // O potencial também diverge: a esquerda herdou 1 da raiz, a direita definiu 2.
        await Refused("template_inheritance_conflict", await Request(table, id, 0, Base with { Level = 3, Potential = 2 }, [left, right], ["level"]));
        await Refused("template_part_differs_from_parent", await Request(table, id, 0, Base with { Level = 3, Variability = .9m }, [left], []));
        await Refused("template_part_without_parent", await Request(table, id, 0, Base, [], ["level"]));
        Assert.Equal(before, await table.Fingerprint());
        var both = await Read(table, await Save(table, id, 0, Base with { Level = 3, Potential = 2 }, [right, left], ["level", "potential"], "Ambos"));
        Assert.Equal((3, 2m), (both.Recipe!.Level, both.Recipe.Potential));
        Assert.Equal(id, both.Sources!["level"].TemplateId);
        Assert.Equal(root, both.Sources["variability"]);
        Assert.Equal(["Direita", "Esquerda"], both.Parents.Select(p => p.Name!).Order());
    }

    [PostgresFact]
    public async Task CyclesMissingRevisionsAndTemplatesFromAnotherCampaignAreRefusedWithoutWriting()
    {
        await using var table = await Open();
        var a = await Save(table, Guid.NewGuid(), 0, Base, name: "A");
        var b = await Save(table, Guid.NewGuid(), 0, Base, [a], [], "B");
        var c = await Save(table, Guid.NewGuid(), 0, Base, [b], [], "C");
        var foreignCampaign = await table.Store.Create(table.Gm.Id, Guid.NewGuid(), "Outra mesa", default);
        var foreign = await table.Library.Save(foreignCampaign, table.Gm, (await Request(table, Guid.NewGuid(), 0, Base, name: "Alheio")) with { ExpectedCampaignRevision = (await table.State(foreignCampaign)).Revision });
        Assert.True(foreign.IsSuccess, foreign.Error);
        var before = await table.Fingerprint();
        async Task Refused(string error, Guid id, long expected, params GenerationTemplatePin[] parents) =>
            Assert.Equal(error, (await table.Library.Save(table.Campaign, table.Gm, await Request(table, id, expected, Base, parents, []))).Error);
        await Refused("template_inheritance_cycle", a.TemplateId, 1, a);
        await Refused("template_inheritance_cycle", a.TemplateId, 1, b);
        await Refused("template_inheritance_cycle", a.TemplateId, 1, c);
        await Refused("template_revision_unavailable", Guid.NewGuid(), 0, a with { Revision = 2 });
        await Refused("template_revision_unavailable", Guid.NewGuid(), 0, new GenerationTemplatePin(Guid.NewGuid(), 1));
        await Refused("template_revision_unavailable", Guid.NewGuid(), 0, foreign.Value!);
        await Refused("invalid_generation_template", Guid.NewGuid(), 0, a, a);
        Assert.Equal("not_found", (await table.Library.Read(table.Campaign, table.Gm, foreign.Value!.TemplateId, 1, (await table.State()).Revision)).Error);
        Assert.Equal(before, await table.Fingerprint());
        Assert.Equal(["A", "B", "C"], (await table.Library.List(table.Campaign, table.Gm)).Value!.Items.Select(item => item.Name!).Order());
    }

    [PostgresFact]
    public async Task StaleRetriesConcurrencyAndNoChangeNeverCreateASecondRevision()
    {
        await using var table = await Open();
        var id = Guid.NewGuid();
        var first = await Request(table, id, 0, Base);
        var attempts = await Task.WhenAll(table.Library.Save(table.Campaign, table.Gm, first), table.Library.Save(table.Campaign, table.Gm, first));
        // A repetição idêntica devolve a mesma versão, sem gravar outra.
        Assert.All(attempts, attempt => Assert.Equal(new(id, 1), attempt.Value));
        Assert.Equal(1, await table.Rows());
        Assert.Equal("stale_generation_draft_revision", (await table.Library.Save(table.Campaign, table.Gm, first with { Name = "Outro" })).Error);
        Assert.Equal("template_unchanged", (await table.Library.Save(table.Campaign, table.Gm, first with { ExpectedTemplateRevision = 1 })).Error);
        Assert.Equal("stale_revision", (await table.Library.Save(table.Campaign, table.Gm, first with { ExpectedTemplateRevision = 1, ExpectedCampaignRevision = 99 })).Error);
        var race = await Task.WhenAll(new[] { "X", "Y" }.Select(name => table.Library.Save(table.Campaign, table.Gm, first with { ExpectedTemplateRevision = 1, Name = name })));
        Assert.Single(race, attempt => attempt.IsSuccess);
        Assert.Single(race, attempt => attempt.Error == "stale_generation_draft_revision");
        Assert.Equal(2, await table.Rows());
    }

    [PostgresFact]
    public async Task OnlyTheMasterReachesTheLibraryAndDraftsAndTemplatesNeverMix()
    {
        await using var table = await Open();
        var template = await Save(table, Guid.NewGuid(), 0, Base);
        var state = await table.State();
        foreach (var error in new[]
        {
            (await table.Library.List(table.Campaign, table.Other)).Error,
            (await table.Library.Read(table.Campaign, table.Other, template.TemplateId, 1, state.Revision)).Error,
            (await table.Library.Save(table.Campaign, table.Other, await Request(table, Guid.NewGuid(), 0, Base))).Error,
            (await table.Library.List(Guid.NewGuid(), table.Gm)).Error
        })
            Assert.Equal("not_found", error);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(table.Store));
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "NPC A")];
        GenerationQuickDraftRequest Draft(Guid id, long expected) => new(id, expected, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion,
            new(state.Revision, "9", 1, 2, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion);
        var draft = Guid.NewGuid();
        Assert.True((await drafts.Save(table.Campaign, table.Gm, Draft(draft, 0))).IsSuccess);
        var before = await table.Fingerprint();
        // O mesmo ID na outra família é recusado dos dois lados, na leitura e na gravação.
        Assert.Equal("generation_draft_integrity_invalid", (await drafts.Read(table.Campaign, table.Gm, template.TemplateId)).Error);
        Assert.Equal("generation_draft_integrity_invalid", (await drafts.Save(table.Campaign, table.Gm, Draft(template.TemplateId, 1))).Error);
        Assert.Equal("generation_draft_integrity_invalid", (await table.Library.Read(table.Campaign, table.Gm, draft, 1, state.Revision)).Error);
        Assert.Equal("generation_draft_integrity_invalid", (await table.Library.Save(table.Campaign, table.Gm, await Request(table, draft, 1, Base))).Error);
        Assert.Equal("template_revision_unreadable", (await table.Library.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, Base, [new(draft, 1)], []))).Error);
        Assert.Equal(before, await table.Fingerprint());
        Assert.Equal(draft, Assert.Single((await drafts.List(table.Campaign, table.Gm)).Value!.Items).DraftId);
        Assert.Equal(template.TemplateId, Assert.Single((await table.Library.List(table.Campaign, table.Gm)).Value!.Items).TemplateId);
        // Nem o estado enviado ao jogador nem a auditoria citam a biblioteca.
        Assert.DoesNotContain(template.TemplateId.ToString("D"), Text(await table.State()));
    }

    [PostgresFact]
    public async Task InvalidRecipesNamesAndPrivatePlansHaveNoWayIn()
    {
        await using var table = await Open();
        var before = await table.Fingerprint();
        async Task Refused(string error, GenerationTemplateRecipe recipe, string name = "Guarda", string[]? own = null) =>
            Assert.Equal(error, (await table.Library.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, recipe, own: own, name: name))).Error);
        await Refused("invalid_generation_quick_request", Base with { Level = 5 });
        await Refused("invalid_generation_quick_request", Base with { Potential = 11 });
        await Refused("invalid_generation_origin_preset", Base with { OriginPreset = "inventada" });
        await Refused("generation_profane_invalid_plan", Base with { OriginPreset = "profane-authored" });
        await Refused("invalid_generation_quick_priorities", Base with { SkillPriorities = ["inventada"] });
        await Refused("invalid_generation_quick_limits", Base with { Limits = new([new(AttributeKind.Strength, Minimum: 9, Maximum: 8)]) });
        foreach (var name in new[] { "", " Guarda", "Guarda\n", new string('x', 81) })
            await Refused("invalid_generation_template", Base, name);
        await Refused("invalid_generation_template", Base, own: [.. GenerationTemplates.Parts, "relic"]);
        await Refused("invalid_generation_template", Base, own: [.. GenerationTemplates.Parts, "level"]);
        Assert.Equal("template_recipe_version_unavailable", (await table.Library.Save(table.Campaign, table.Gm,
            await Request(table, Guid.NewGuid(), 0, Base) with { RecipeVersion = "outra" })).Error);
        Assert.Equal(before, await table.Fingerprint());
        // O que é de um indivíduo não tem campo: chegar no pedido derruba o pedido inteiro.
        foreach (var field in new[] { "InitialRelics", "InitialProfanes", "InitialAvatars", "InitialFirstEchoes", "InitialImmortals", "InitialNaturals", "SeedOverrides", "Seed" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationTemplateRecipe>(Text(Base)[..^1] + $",\"{field}\":[]}}"));
        // Limites que não cabem no orçamento não são erro de receita: a geração é que recusa, com o próprio motivo.
        Assert.NotNull((await Read(table, await Save(table, Guid.NewGuid(), 0, Base with { Limits = new([new(AttributeKind.Strength, Minimum: 5000)]) }))).Recipe);
    }

    // Ilegível não é ausente: a lista mostra o que não abre, com o motivo, e os outros continuam utilizáveis.
    [PostgresFact]
    public async Task DamagedOrOldRecipeRevisionsStayListedWithTheReasonAndNeverResolve()
    {
        await using var table = await Open();
        var old = await Save(table, Guid.NewGuid(), 0, Base, name: "Antigo");
        var child = await Save(table, Guid.NewGuid(), 0, Base, [old], [], "Filho");
        await Save(table, Guid.NewGuid(), 0, Base, name: "Inteiro");
        async Task Rewrite(Guid id, string from, string to, bool rehash)
        {
            await using var query = table.Db.CreateCommand("UPDATE generation_draft_revisions SET snapshot_json=replace(snapshot_json,$3,$4)"
                + (rehash ? ",snapshot_hash=upper(encode(sha256(convert_to(replace(snapshot_json,$3,$4),'UTF8')),'hex'))" : "") + " WHERE campaign_id=$1 AND draft_id=$2");
            query.Parameters.AddWithValue(table.Campaign); query.Parameters.AddWithValue(id); query.Parameters.AddWithValue(from); query.Parameters.AddWithValue(to);
            Assert.Equal(1, await query.ExecuteNonQueryAsync());
        }
        await Rewrite(old.TemplateId, GenerationQuickPreview.Version, "receita-antiga", rehash: true);
        var page = (await table.Library.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal(0, page.Unreadable);
        Assert.Equal(("template_recipe_version_unavailable", "template_recipe_version_unavailable", null),
            (page.Items.Single(i => i.Name == "Antigo").Problem, page.Items.Single(i => i.Name == "Filho").Problem, page.Items.Single(i => i.Name == "Inteiro").Problem));
        Assert.All(page.Items, item => Assert.NotEqual(item.Problem is null, item.Recipe is null));
        await Rewrite(old.TemplateId, "\"Name\"", "\"Nome\"", rehash: true);
        page = (await table.Library.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal("template_revision_unreadable", page.Items.Single(i => i.TemplateId == old.TemplateId).Problem);
        Assert.Equal("template_revision_unreadable", page.Items.Single(i => i.TemplateId == child.TemplateId).Problem);
        // Conteúdo que não confere com o próprio selo nem é interpretado: só é contado.
        await Rewrite(old.TemplateId, "\"Nome\"", "\"Name\"", rehash: false);
        page = (await table.Library.List(table.Campaign, table.Gm)).Value!;
        Assert.Equal((1, 2), (page.Unreadable, page.Items.Length));
    }

    [PostgresFact]
    public async Task ListingPagesEveryTemplateOnceAndIgnoresDraftsInTheCursor()
    {
        await using var table = await Open();
        var names = Enumerable.Range(0, 7).Select(i => $"T{i}").ToArray();
        foreach (var name in names) await Save(table, Guid.NewGuid(), 0, Base, name: name);
        var documents = new GenerationDraftService(table.Store);
        for (var i = 0; i < 9; i++)
            Assert.True((await documents.Save(table.Campaign, table.Gm, new(Guid.NewGuid(), 0, (await table.State()).Revision, 1, "{\"fixture\":1}"))).IsSuccess);
        var seen = new List<string>(); Guid? after = null; var pages = 0;
        do
        {
            var page = (await table.Library.List(table.Campaign, table.Gm, after, 3)).Value!;
            seen.AddRange(page.Items.Select(item => item.Name!)); after = page.Next; pages++;
        } while (after is not null);
        Assert.Equal(3, pages);
        Assert.Equal(names, seen.Order());
        var drafts = (await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).List(table.Campaign, table.Gm, limit: 9)).Value!;
        // Nove rascunhos cabem numa página de nove: os sete templates não ocupam lugar nem abrem outra.
        Assert.Null(drafts.Next);
        Assert.Equal("invalid_generation_draft_page", (await table.Library.List(table.Campaign, table.Gm, limit: 21)).Error);
    }

    // Grava por fora, com selo correto: o registro confere consigo mesmo, mas o conteúdo não é o que a biblioteca escreve.
    private static async Task Force(Table table, Guid id, long revision, int schemaVersion, string json, bool seal = true)
    {
        await using var query = table.Db.CreateCommand("""
            INSERT INTO generation_draft_revisions (campaign_id,draft_id,revision,campaign_revision,updated_by,schema_version,snapshot_json,snapshot_hash) VALUES ($1,$2,$3,0,$4,$5,$6,$7)
            ON CONFLICT (campaign_id,draft_id,revision) DO UPDATE SET schema_version=$5,snapshot_json=$6,snapshot_hash=$7
            """);
        foreach (var value in new object[] { table.Campaign, id, revision, table.Gm.Id, schemaVersion, json,
            seal ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))) : new string('0', 64) })
            query.Parameters.AddWithValue(value);
        Assert.Equal(1, await query.ExecuteNonQueryAsync());
    }
    private static async Task<string> Stored(Table table, GenerationTemplatePin pin)
    {
        await using var tx = await table.Store.BeginDraft(table.Campaign, default);
        return (await tx.ReadRevision(pin.TemplateId, pin.Revision, default))!.SnapshotJson;
    }

    [PostgresFact]
    public async Task SealedButInvalidContentIsRefusedWithoutHidingTheOtherTemplatesOrWriting()
    {
        await using var table = await Open();
        var parent = await Save(table, Guid.NewGuid(), 0, Base, name: "Base");
        var child = await Save(table, Guid.NewGuid(), 0, Base, [parent], [], "Filha");
        var whole = await Save(table, Guid.NewGuid(), 0, Base, name: "Inteiro");
        var original = await Stored(table, parent);
        foreach (var (part, value) in new[]
        {
            ("level", "null"), ("level", "7"), ("level", "{\"Level\":null}"), ("level", "{\"Level\":\"2\"}"), ("level", "{\"Level\":99}"), ("level", "{\"Level\":2,\"Choices\":[null]}"),
            ("level", "{\"Level\":2,\"Extra\":1}"), ("potential", "null"), ("potential", "{\"Potential\":11}"), ("energyStock", "null"), ("variability", "null"), ("variability", "2"),
            ("specialization", "null"), ("specialization", "{\"Percent\":0,\"Primary\":null,\"Secondary\":[]}"), ("specialization", "{\"Percent\":50,\"Primary\":[],\"Secondary\":[]}"),
            ("skillPriorities", "[null]"), ("masteryPriorities", "{}"), ("limits", "{\"Attributes\":[null]}"), ("limits", "3"), ("origin", "5"), ("origin", "\"inventada\"")
        })
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(original)!;
            node["Own"]![part] = System.Text.Json.Nodes.JsonNode.Parse(value);
            await Force(table, parent.TemplateId, 1, GenerationTemplates.SchemaVersion, node.ToJsonString());
            var label = $"{part}: {value}";
            var before = await table.Fingerprint();
            var page = (await table.Library.List(table.Campaign, table.Gm)).Value!;
            Assert.Equal(3, page.Items.Length);
            foreach (var item in page.Items)
                Assert.True((item.TemplateId == whole.TemplateId ? null : "template_revision_unreadable") == item.Problem && item.Problem is null == item.Recipe is not null, $"{label}: {item.TemplateId} {item.Problem}");
            Assert.True((await Read(table, child)).Problem == "template_revision_unreadable", label);
            // Nem uma filha nova aceita a base, nem uma versão nova passa por cima da que não abre.
            Assert.True((await table.Library.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, Base, [parent], []))).Error is "template_revision_unreadable" or "template_part_differs_from_parent", label);
            Assert.True((await table.Library.Save(table.Campaign, table.Gm, await Request(table, parent.TemplateId, 1, Base))).Error == "template_revision_unreadable", label);
            Assert.Equal(before, await table.Fingerprint());
        }
        await Force(table, parent.TemplateId, 1, GenerationTemplates.SchemaVersion, original);
        Assert.All((await table.Library.List(table.Campaign, table.Gm)).Value!.Items, item => Assert.Null(item.Problem));
    }

    [PostgresFact]
    public async Task TheNameOfABaseOnlyAppearsWhenItsOwnRecordIsTrustworthy()
    {
        await using var table = await Open();
        var parent = await Save(table, Guid.NewGuid(), 0, Base, name: "Base");
        var child = await Save(table, Guid.NewGuid(), 0, Base, [parent], [], "Filha");
        var original = await Stored(table, parent);
        Assert.Equal("Base", (await Read(table, child)).Parents.Single().Name);
        await Force(table, parent.TemplateId, 1, GenerationTemplates.SchemaVersion, original.Replace("\"Base\"", "\"Trocado\""), seal: false);
        Assert.Equal((null, "template_revision_unreadable"), ((await Read(table, child)).Parents.Single().Name, (await Read(table, child)).Problem));
        await Force(table, parent.TemplateId, 1, 1, original);
        Assert.Equal((null, "template_revision_unreadable"), ((await Read(table, child)).Parents.Single().Name, (await Read(table, child)).Problem));
    }

    // Base que sumiu bloqueia versão nova; receita antiga não, porque o que ela herda ainda se lê.
    [PostgresFact]
    public async Task AMissingBaseBlocksANewRevisionButAnOldRecipeVersionMayBeRecovered()
    {
        await using var table = await Open();
        var parent = await Save(table, Guid.NewGuid(), 0, Base, name: "Base");
        var child = await Save(table, Guid.NewGuid(), 0, Base, [parent], [], "Filha");
        var original = await Stored(table, child);
        await Force(table, child.TemplateId, 1, GenerationTemplates.SchemaVersion, original.Replace(parent.TemplateId.ToString("D"), Guid.NewGuid().ToString("D")));
        var before = await table.Fingerprint();
        Assert.Equal("template_revision_unavailable", (await Read(table, child)).Problem);
        foreach (var request in new[] { await Request(table, child.TemplateId, 1, Base with { Level = 3 }), await Request(table, child.TemplateId, 1, Base, [parent], []) })
            Assert.Equal("template_revision_unavailable", (await table.Library.Save(table.Campaign, table.Gm, request)).Error);
        Assert.Equal(before, await table.Fingerprint());
        await Force(table, child.TemplateId, 1, GenerationTemplates.SchemaVersion, original.Replace(GenerationQuickPreview.Version, "receita-antiga"));
        Assert.Equal(("Filha", "template_recipe_version_unavailable"), ((await Read(table, child)).Name!, (await Read(table, child)).Problem!));
        var old = await Stored(table, child);
        var recovered = await Read(table, await Save(table, child.TemplateId, 1, Base with { Level = 3 }, [parent], ["level"], "Filha"));
        Assert.Equal((3, null), (recovered.Recipe!.Level, recovered.Problem));
        Assert.Equal(old, await Stored(table, child));
    }

    // A última versão do ID é escolhida antes da família: uma versão antiga nunca reaparece no lugar de uma mais nova que não abre.
    [PostgresFact]
    public async Task AnOlderRevisionNeverResurfacesWhenTheLatestOneBelongsToAnotherFormat()
    {
        await using var table = await Open();
        var mixed = new List<Guid>();
        foreach (var schema in new[] { 1, 7 })
        {
            var pin = await Save(table, Guid.NewGuid(), 0, Base, name: $"Misto {schema}");
            await Force(table, pin.TemplateId, 2, schema, "{\"fixture\":1}");
            mixed.Add(pin.TemplateId);
        }
        // O caminho inverso: um rascunho cuja última versão diz ser de outro formato.
        var review = new[] { new GenerationQuickReviewRow(0, true, true, false, "NPC A") };
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(table.Store));
        var draft = Guid.NewGuid();
        Assert.True((await drafts.Save(table.Campaign, table.Gm, new(draft, 0, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion,
            new((await table.State()).Revision, "9", 1, 2, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        await Force(table, draft, 2, 7, "{\"fixture\":1}");
        foreach (var name in new[] { "A", "B", "C" }) await Save(table, Guid.NewGuid(), 0, Base, name: name);
        var seen = new List<string>(); var unreadable = 0; Guid? after = null; var pages = 0;
        do
        {
            var page = (await table.Library.List(table.Campaign, table.Gm, after, 2)).Value!;
            seen.AddRange(page.Items.Select(item => item.Name!)); unreadable += page.Unreadable; after = page.Next; pages++;
        } while (after is not null);
        // Cinco templates: três inteiros e dois que não abrem. O rascunho não entra na conta nem ocupa lugar.
        Assert.Equal((3, 2), (pages, unreadable));
        Assert.Equal(["A", "B", "C"], seen.Order());
        Assert.Empty((await drafts.List(table.Campaign, table.Gm)).Value!.Items);
        foreach (var id in mixed)
            Assert.Equal("generation_draft_integrity_invalid", (await table.Library.Save(table.Campaign, table.Gm, await Request(table, id, 2, Base))).Error);
    }

    [PostgresFact]
    public async Task FailureWhileWritingLeavesNothingAndTheSameRequestWorksAfterwards()
    {
        await using var table = await Open();
        var parent = await Save(table, Guid.NewGuid(), 0, Base);
        var before = await table.Fingerprint();
        var request = await Request(table, Guid.NewGuid(), 0, Base, [parent], []);
        await using (var fail = table.Db.CreateCommand("ALTER TABLE generation_draft_revisions ADD CONSTRAINT fixture_template_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => table.Library.Save(table.Campaign, table.Gm, request));
            Assert.Equal(before, await table.Fingerprint());
        }
        finally { await using var drop = table.Db.CreateCommand("ALTER TABLE generation_draft_revisions DROP CONSTRAINT fixture_template_reject"); await drop.ExecuteNonQueryAsync(); }
        Assert.True((await table.Library.Save(table.Campaign, table.Gm, request)).IsSuccess);
        // Uma linhagem comprida demais é recusada por inteiro, sem gravar parte dela.
        var last = parent;
        for (var i = 0; i < GenerationTemplates.MaximumLineage; i++)
        {
            var next = await table.Library.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, Base, [last], []));
            if (!next.IsSuccess)
            {
                before = await table.Fingerprint();
                Assert.Equal("template_resolution_limit", next.Error);
                return;
            }
            last = next.Value!;
        }
        before = await table.Fingerprint();
        Assert.Equal("template_resolution_limit", (await table.Library.Save(table.Campaign, table.Gm, await Request(table, Guid.NewGuid(), 0, Base, [last], []))).Error);
        Assert.Equal(before, await table.Fingerprint());
    }

    // D09-158: o template cita receita, arquétipo e loadout por versão, sem copiar nem depender deles.
    [PostgresFact]
    public async Task ATemplateCitesSavedSetsByVersionWithoutCopyingInheritingOrChangingTheRecipe()
    {
        await using var table = await Open();
        var revision = (await table.State()).Revision;
        Guid talents = Guid.NewGuid(), archetype = Guid.NewGuid(), plain = Guid.NewGuid(), id = Guid.NewGuid();
        async Task Archetype(long expected, int strength) => Assert.True((await new GenerationArchetypes(table.Store).Save(table.Campaign, table.Gm, new(archetype, expected, revision, "Batedor",
            new(strength, [AttributeKind.Strength, AttributeKind.Speed], [AttributeKind.Precision, AttributeKind.Constitution], ["stealth"], [])))).IsSuccess);
        await Archetype(0, 50);
        var bare = await Save(table, plain, 0, Base, name: "Sem kit");
        async Task<Result<GenerationTemplatePin>> Ask(GenerationTemplateKit kit, long expected = 0, GenerationTemplatePin[]? parents = null, string[]? own = null) =>
            await table.Library.Save(table.Campaign, table.Gm, (await Request(table, id, expected, Base, parents, own)) with { Kit = kit });

        // Vazio, inexistente, versão que não há, biblioteca trocada e nome vindo de fora são recusados.
        Assert.Equal("invalid_generation_template", (await Ask(new())).Error);
        Assert.Equal("invalid_generation_template", (await Ask(new(Archetype: new(archetype, 1, "Outro")))).Error);
        Assert.Equal("template_set_unavailable", (await Ask(new(Talents: new(talents, 1)))).Error);
        Assert.Equal("template_set_unavailable", (await Ask(new(Archetype: new(archetype, 2)))).Error);
        Assert.Equal("template_set_unavailable", (await Ask(new(Equipment: new(archetype, 1)))).Error);
        Assert.Equal("template_set_unavailable", (await Ask(new(Archetype: new(plain, 1)))).Error);

        var pin = (await Ask(new(Archetype: new(archetype, 1)))).Value!;
        await Archetype(1, 75);
        var view = await Read(table, pin);
        Assert.Equal(new GenerationTemplateSet(archetype, 1, "Batedor", 2), view.Kit!.Archetype);
        Assert.Equal((null, null, null), (view.Kit.Equipment, view.Kit.Talents, view.Problem));
        // A receita é a mesma de um template sem kit, e o texto gravado de quem não usa kit não ganha campo.
        Assert.Equal(JsonSerializer.Serialize((await Read(table, bare)).Recipe), JsonSerializer.Serialize(view.Recipe));
        await using var command = table.Db.CreateCommand("SELECT snapshot_json FROM generation_draft_revisions WHERE draft_id=$1");
        command.Parameters.AddWithValue(plain);
        Assert.DoesNotContain("Kit", (string)(await command.ExecuteScalarAsync())!);
        // Trocar só o kit é uma versão nova; quem usa este como base não herda os conjuntos.
        Assert.Equal("template_unchanged", (await Ask(new(Archetype: new(archetype, 1)), 1)).Error);
        Assert.Equal(2, (await Ask(new(Archetype: new(archetype, 2)), 1)).Value!.Revision);
        Assert.Null((await Read(table, await Save(table, Guid.NewGuid(), 0, Base, [pin], [], "Filho"))).Kit);
    }
}
