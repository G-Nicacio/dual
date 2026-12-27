using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-153: a conferência um por um aponta só quem tem o problema, e a confirmação continua de todos ou de nenhum.
public sealed class GenerationStarterCheckTests
{
    private sealed record Table(NpgsqlDataSource Db, CampaignStore Store, UserIdentity Gm, Guid Campaign) : IAsyncDisposable
    {
        public GenerationStarterConfirmation Starter => new(Store, TimeProvider.System);
        public GenerationQuickDrafts Drafts => new(new GenerationDraftService(Store));
        public Task<CampaignState> State() => GenerationDraftPersistenceTests.State(Store, Campaign);
        public async Task Run(CampaignAction action, AssetChange? change = null)
        {
            var done = await new CampaignService(Store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System).Execute(Campaign, Gm,
                new(Guid.NewGuid(), (await State()).Revision, action, AssetChange: change, Reason: "Fixture"));
            Assert.True(done.IsSuccess, done.Error);
        }
        public async Task Relic(string name)
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{name}", "Alma QA")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{name}", "Técnica QA", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{name}", SoulId: $"soul-{name}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{name}", "Relíquia QA", $"soul-{name}", "", "", "", "Original", 30, 100))
            })
                await Run(CampaignAction.Assets, change with { Reason = "Fixture" });
        }
        public async Task<GenerationStarterRequest> Save(Guid draft, long revision, GenerationQuickRequest recipe, GenerationQuickReviewRow[] review)
        {
            var now = (await State()).Revision;
            var saved = await Drafts.Save(Campaign, Gm, new(draft, revision, GenerationQuickPreview.Version, 1, recipe with { ExpectedRevision = now }, review, SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, saved.Error);
            return new(revision + 1, now, review);
        }
        public async Task Confirm(Guid draft, GenerationStarterRequest request)
        {
            var ready = await Starter.Prepare(Campaign, Gm, draft, request);
            Assert.True(ready.IsSuccess, ready.Error);
            var done = await Starter.Confirm(Campaign, Gm, draft, new(Guid.NewGuid(), ready.Value!.Seal, request));
            Assert.True(done.IsSuccess, done.Error);
        }
        // Confere que nada foi gravado, que o lote inteiro é recusado, e devolve o motivo de cada um. Together: o que só impede o conjunto.
        public async Task<string?[]> Check(Guid draft, GenerationStarterRequest request, string? whole, string? together = null)
        {
            var before = JsonSerializer.Serialize(await State());
            Assert.Equal(whole, (await Starter.Prepare(Campaign, Gm, draft, request)).Error);
            var check = await Starter.Check(Campaign, Gm, draft, request);
            Assert.True(check.IsSuccess, check.Error);
            Assert.Equal(together, check.Value!.Together);
            Assert.Equal(before, JsonSerializer.Serialize(await State()));
            Assert.Equal(request.Review.Where(row => row.Selected).Select(row => row.Slot), check.Value!.Candidates.Select(row => row.Slot));
            return [.. check.Value.Candidates.Select(row => row.Error)];
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
    private static async Task<Table> Open()
    {
        var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var table = new Table(db, store, gm, await store.Create(gm.Id, Guid.NewGuid(), "Check fixture", default));
        await table.Run(CampaignAction.InstallReviewedStarterTalents);
        return table;
    }
    private static GenerationQuickReviewRow[] Review(params string[] names) => [.. names.Select((name, slot) => new GenerationQuickReviewRow(slot, false, true, false, name))];
    private static GenerationQuickRequest Recipe(int quantity, int level = 2) => new(0, "42", quantity, level, 1, 10000, .25m);

    [PostgresFact]
    public async Task ABadNameOrAnAlreadyConfirmedCandidateMarksOnlyItself()
    {
        await using var table = await Open();
        var draft = Guid.NewGuid();
        var review = Review("Ana", "", "Caio");
        var request = await table.Save(draft, 0, Recipe(3), review);
        Assert.Equal<string?[]>([null, "generation_confirmation_name_required", null], await table.Check(draft, request, "generation_confirmation_name_required"));
        // Com lista de nomes, o em branco também fecha.
        Assert.Equal<string?[]>([null, null, null], await table.Check(draft, request with { Narrative = new(Names: ["Bia"]) }, null));

        // Um nome só para dois em branco, sem repetir: cada um fecharia, os dois juntos não.
        var blank = Guid.NewGuid();
        Assert.Equal<string?[]>([null, null], await table.Check(blank, await table.Save(blank, 0, Recipe(2), Review("", "")) with { Narrative = new(Names: ["Bia"], UniqueNames: true) },
            "generation_narrative_names_insufficient", "generation_narrative_names_insufficient"));

        var only = review.Select(row => row with { Selected = row.Slot == 0, Name = row.Slot == 1 ? "Bia" : row.Name }).ToArray();
        await table.Confirm(draft, await table.Save(draft, 1, Recipe(3), only));
        Assert.True((await table.Drafts.Revalidate(table.Campaign, table.Gm, draft, new(2, (await table.State()).Revision))).IsSuccess);
        request = await table.Save(draft, 3, Recipe(3), [.. only.Select(row => row with { Selected = true })]);
        Assert.Equal<string?[]>(["generation_candidate_already_confirmed", null, null], await table.Check(draft, request, "generation_candidate_already_confirmed"));
    }

    [PostgresFact]
    public async Task AUsedNaturalGrantMarksOnlyItsOwner()
    {
        await using var table = await Open();
        var recipe = Recipe(3) with { InitialNaturals = [new(Guid.NewGuid(), 1, AttributeKind.Will, 40, 3, "Fixture")] };
        var review = Review("Ana", "Bia", "Caio");
        var first = Guid.NewGuid();
        await table.Confirm(first, await table.Save(first, 0, recipe, [.. review.Select(row => row with { Selected = row.Slot == 1 })]));
        var second = Guid.NewGuid();
        Assert.Equal<string?[]>([null, "generation_natural_already_used", null], await table.Check(second, await table.Save(second, 0, recipe, review), "generation_natural_already_used"));
    }

    // Quatro talentos sem pré-requisito bastam para o N1. Quem saiu no N4 precisa de mais, e só ele fica marcado.
    [PostgresFact]
    public async Task ACatalogTooShortForOneLevelLeavesTheLowerOnesFree()
    {
        await using var table = await Open();
        var roots = (await table.State()).TalentCatalog!.Where(talent => talent is { MinimumLevel: 1, Prerequisites.Length: 0 } && talent.TypedPrerequisites is not { Length: > 0 }).Select(talent => talent.Id).Take(4).ToArray();
        Assert.Equal(4, roots.Length);
        await using (var trim = table.Db.CreateCommand("""
            UPDATE app_campaigns SET state=jsonb_set(state,'{TalentCatalog}',(SELECT jsonb_agg(item)
            FROM jsonb_array_elements(state->'TalentCatalog') item WHERE item->>'Id'=ANY($2))) WHERE id=$1
            """))
        {
            trim.Parameters.AddWithValue(table.Campaign);
            trim.Parameters.AddWithValue(roots);
            Assert.Equal(1, await trim.ExecuteNonQueryAsync());
        }
        var draft = Guid.NewGuid();
        var request = await table.Save(draft, 0, Recipe(6, 1) with { LevelChoices = [new(1, 1), new(4, 1)] }, Review("A", "B", "C", "D", "E", "F"));
        var levels = (await table.Drafts.Read(table.Campaign, table.Gm, draft)).Value!.Preview.Candidates.Select(row => row.Level!.Value).ToArray();
        Assert.Equal([1, 4], levels.Distinct().Order());
        Assert.Equal(levels.Select(level => level == 4 ? "starter_catalog_not_ready" : null), await table.Check(draft, request, "starter_catalog_not_ready"));
    }

    // Origem pura pede uma Inata por candidato. A que veio incompleta é de um só; a que falta deixa o pedido inteiro torto.
    [PostgresFact]
    public async Task AnUnfinishedInnateMarksOnlyItsOwnerAndAMissingOneRefusesTheWholeRequest()
    {
        await using var table = await Open();
        var draft = Guid.NewGuid();
        var request = await table.Save(draft, 0, Recipe(3) with { OriginPreset = "pure-demon" }, Review("Ana", "Bia", "Caio"));
        InitialNarrativeInnate[] innates = [.. Enumerable.Range(0, 3).Select(slot => new InitialNarrativeInnate(slot, $"Inata {slot}", "Conceito", "Descrição", "Limites"))];
        Assert.Equal<string?[]>([null, null, null], await table.Check(draft, request with { InitialInnates = innates }, null));
        Assert.Equal<string?[]>([null, "generation_innate_invalid_plan", null], await table.Check(draft, request with { InitialInnates = [innates[0], innates[1] with { Name = "" }, innates[2]] }, "generation_innate_invalid_plan"));
        Assert.All(await table.Check(draft, request with { InitialInnates = innates[..2] }, "generation_innate_invalid_plan"), error => Assert.Equal("generation_innate_invalid_plan", error));
    }

    [PostgresFact]
    public async Task ARelicTakenOrRefusedMarksOnlyItsOwner()
    {
        await using var table = await Open();
        await table.Relic("a");
        await table.Relic("b");
        InitialCandidateRelic a = new(0, "relic-a", "Forma A", true, "Consentimento QA"), b = new(1, "relic-b", "Forma B", true, "Consentimento QA");
        // Até o N4 a Relíquia é escolhida na confirmação.
        var low = Guid.NewGuid();
        var request = await table.Save(low, 0, Recipe(3), Review("Ana", "Bia", "Caio"));
        Assert.Equal<string?[]>([null, "generation_relic_invalid_plan", null], await table.Check(low, request with { InitialRelics = [a, b with { Consent = false }] }, "generation_relic_invalid_plan"));
        Assert.Equal<string?[]>([null, "generation_relic_unavailable", null], await table.Check(low, request with { InitialRelics = [a, b with { RelicId = "missing" }] }, "generation_relic_unavailable"));
        // A mesma para dois é conflito do conjunto: nenhum dos dois é o culpado sozinho.
        Assert.Equal<string?[]>([null, null, null], await table.Check(low, request with { InitialRelics = [a, b with { RelicId = "relic-a" }] }, "generation_relic_invalid_plan", "generation_relic_invalid_plan"));
        // Conflito de dois e erro de um terceiro aparecem os dois, cada um no seu lugar.
        Assert.Equal<string?[]>([null, null, "generation_relic_unavailable"], await table.Check(low, request with { InitialRelics = [a, b with { RelicId = "relic-a" }, new(2, "missing", "Forma", true, "Fixture")] },
            "generation_relic_invalid_plan", "generation_relic_invalid_plan"));
        // Posição fora da seleção é defeito do pedido, e vale para todos.
        Assert.All(await table.Check(low, request with { InitialRelics = [a, b with { Slot = 9 }] }, "generation_relic_invalid_plan"), error => Assert.Equal("generation_relic_invalid_plan", error));

        // Do N5 em diante ela faz parte do plano salvo. Outra ficha leva a de Bia, e só Bia deixa de fechar.
        var high = Guid.NewGuid();
        var recipe = Recipe(2, 5) with { InitialRelics = [a, b] };
        var review = Review("Ana", "Bia");
        await table.Save(high, 0, recipe, review);
        var other = Guid.NewGuid();
        await table.Confirm(other, (await table.Save(other, 0, Recipe(1, 5) with { InitialRelics = [b with { Slot = 0 }] }, Review("Outro"))) with { InitialRelics = [b with { Slot = 0 }] });
        Assert.True((await table.Drafts.Revalidate(table.Campaign, table.Gm, high, new(1, (await table.State()).Revision))).IsSuccess);
        request = new(2, (await table.State()).Revision, review, InitialRelics: [a, b]);
        Assert.Equal<string?[]>([null, "generation_relic_unavailable"], await table.Check(high, request, "generation_relic_unavailable"));
    }
}
