using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-159: os quinze templates iniciais que a tela oferece, lidos do mesmo arquivo que o teste dela confere.
[Collection("PostgreSQL")]
public sealed class StarterTemplateTests
{
    private sealed record Starter(string Id, string Name, GenerationTemplateRecipe Recipe);
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Starter[] Starters = Load();
    public static TheoryData<string> Ids => [.. Starters.Select(item => item.Id)];

    private static Starter[] Load()
    {
        using var file = typeof(StarterTemplateTests).Assembly.GetManifestResourceStream("starter-templates.json")!;
        return JsonSerializer.Deserialize<Starter[]>(file, JsonSerializerOptions.Web)!;
    }
    private static GenerationTemplateRecipe Recipe(string id) => Starters.Single(item => item.Id == id).Recipe;
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickResult Build(CampaignState state, GenerationTemplateRecipe recipe, int quantity = 4)
    {
        var built = GenerationQuickPreview.Build(state, Master, new(state.Revision, "159", quantity, recipe.Level, recipe.Potential, recipe.EnergyStock, recipe.Variability,
            recipe.Specialization, recipe.Primary, recipe.Secondary, SkillPriorities: recipe.SkillPriorities, MasteryPriorities: recipe.MasteryPriorities, Genetics: recipe.Genetics,
            OriginPreset: recipe.OriginPreset, Limits: recipe.Limits, LevelChoices: recipe.LevelChoices, VariabilityOverrides: recipe.VariabilityOverrides,
            ExtremeChance: recipe.ExtremeChance, Optimization: recipe.Optimization));
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }

    [Fact]
    public void ThereAreFifteenAndNoneCarriesAnAnchorAnOriginOrARandomLevel()
    {
        Assert.Equal(15, Starters.Length);
        Assert.Equal(15, Starters.Select(item => item.Name).Distinct().Count());
        Assert.All(Starters, item =>
        {
            Assert.Equal(new GenerationQuickOptimization(60, 50), item.Recipe.Optimization);
            Assert.Null(item.Recipe.OriginPreset); Assert.Null(item.Recipe.LevelChoices); Assert.Null(item.Recipe.Genetics); Assert.Null(item.Recipe.ExtremeChance);
        });
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void EachOneSpendsExactlyTheLegalBudgetAndGrantsNothing(string id)
    {
        var state = State(); var recipe = Recipe(id); var result = Build(state, recipe); var budget = SheetRules.Budget(recipe.Level);
        Assert.All(result.Candidates, row =>
        {
            Assert.Equal(budget.Attributes, row.Attributes.Sum(item => item.Cost + item.Invested));
            Assert.Equal(budget.Skills, row.Skills.Sum(item => item.Points));
            Assert.Equal(budget.Masteries, row.Masteries!.Sum(item => item.PurchasedPoints));
            Assert.All(row.Skills, item => Assert.InRange(item.Points, 0, 10));
            Assert.All(row.Masteries!, item => Assert.InRange(item.Rank, 0, 5));
        });
        Assert.Equal((recipe.Level, recipe.Potential, recipe.EnergyStock), (result.Level, result.Potential, result.EnergyStock));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void WhatTheMasterFixedOutsideTheStarterIsObeyed(string id)
    {
        var state = State(); var starter = Recipe(id);
        // As mesmas preferências, com nível sorteado, estoque sorteado, mínimo e exclusão digitados no formulário.
        var attributes = Enum.GetValues<AttributeKind>().Select(kind => new GenerationQuickAttributeLimit(kind, kind == AttributeKind.Strength ? 20 : null, null,
            starter.Limits?.Attributes?.SingleOrDefault(limit => limit.Kind == kind)?.Weight)).Where(limit => limit.Minimum is not null || limit.Weight is not null).ToArray();
        var skills = (starter.Limits?.Skills ?? []).Where(limit => limit.Id != "athletics").Append(new("athletics", Excluded: true)).ToArray();
        var priorities = starter.SkillPriorities?.Where(skill => skill != "athletics").ToArray();
        var recipe = starter with
        {
            LevelChoices = [new(2, 1), new(4, 1)],
            Genetics = new(null, new(5000, 8000, 7000)),
            SkillPriorities = priorities is { Length: > 0 } ? priorities : null,
            Limits = (starter.Limits ?? new()) with { Attributes = attributes, Skills = skills }
        };
        Assert.All(Build(state, recipe, 8).Candidates, row =>
        {
            Assert.Contains(row.Level!.Value, new[] { 2, 4 });
            Assert.InRange(row.Genetics!.EnergyStock, 5000, 8000);
            Assert.True(row.Attributes.Single(item => item.Kind == AttributeKind.Strength).Base >= 20);
            Assert.Equal(0, row.Skills.SingleOrDefault(item => item.Id == "athletics")?.Points ?? 0);
            Assert.Equal(SheetRules.Budget(row.Level!.Value).Skills, row.Skills.Sum(item => item.Points));
        });
    }

    [PostgresFact]
    public async Task ACopyIsAnOrdinaryCampaignTemplateAndEditingItChangesNeitherTheOldVersionNorTheCampaign()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db); var gm = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Starter fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var before = await State(); var library = new GenerationTemplates(store);
        async Task<GenerationTemplatePin> Save(Guid id, long expected, string name, GenerationTemplateRecipe recipe)
        {
            var saved = await library.Save(campaign, gm, new(id, expected, before.Revision, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion, name, [], GenerationTemplates.Parts, recipe));
            Assert.True(saved.IsSuccess, saved.Error); return saved.Value!;
        }
        foreach (var starter in Starters)
        {
            var id = Guid.NewGuid(); var first = await Save(id, 0, $"{starter.Name} (cópia do inicial)", starter.Recipe);
            await Save(id, 1, starter.Name, starter.Recipe with { Level = 1, Optimization = null });
            var read = await library.Read(campaign, gm, id, first.Revision, before.Revision);
            Assert.True(read.IsSuccess, read.Error); Assert.Null(read.Value!.Problem);
            // A versão guardada gera as mesmas pessoas que o inicial, mesmo depois de a cópia ganhar uma versão nova.
            var campaignState = StarterTemplateTests.State();
            Assert.Equal(JsonSerializer.Serialize(Build(campaignState, starter.Recipe, 1).Candidates), JsonSerializer.Serialize(Build(campaignState, read.Value.Recipe!, 1).Candidates));
        }
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await State()));
    }
}
