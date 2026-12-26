using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

// D09-006 e D09-143: variabilidade geral, com valor próprio por categoria.
public sealed class GenerationVariabilityTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(CampaignState state, decimal general, GenerationQuickVariability? own) =>
        new(state.Revision, "42", 12, 4, 1, 10000, general, VariabilityOverrides: own);
    private static GenerationQuickResult Built(CampaignState state, GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static string Attributes(GenerationQuickRow row) => string.Join(',', row.Attributes.Select(item => item.Invested));
    private static string Skills(GenerationQuickRow row) => string.Join(',', row.Skills.Select(item => item.Points));
    private static string Masteries(GenerationQuickRow row) => JsonSerializer.Serialize(row.Masteries);
    private static int Kinds(GenerationQuickResult result, Func<GenerationQuickRow, string> read) => result.Candidates.Select(read).Distinct().Count();

    [Fact]
    public void ARecipeWithoutTheFieldKeepsItsNumbersAndItsShape()
    {
        var state = State();
        var old = Built(state, Request(state, .25m, null));
        Assert.DoesNotContain("VariabilityOverrides", JsonSerializer.Serialize(old));
        // O que ela fazia: atributos pela geral, perícias livres e maestrias iguais em todos.
        var same = Built(state, Request(state, .25m, new(Skills: 1, Masteries: 0)));
        Assert.Equal(JsonSerializer.Serialize(old.Candidates), JsonSerializer.Serialize(same.Candidates));
        Assert.Equal(1, Kinds(old, Masteries));
        Assert.Equal("{\"Skills\":1,\"Masteries\":0}", JsonSerializer.Serialize(same.VariabilityOverrides));
    }

    [Fact]
    public void BlankInheritsTheGeneralAndExplicitZeroIsZero()
    {
        var state = State();
        foreach (var general in new[] { 0m, .6m, 1m })
            Assert.Equal(JsonSerializer.Serialize(Built(state, Request(state, general, new())).Candidates),
                JsonSerializer.Serialize(Built(state, Request(state, general, new(general, general, general))).Candidates));
        var still = Built(state, Request(state, 0, new()));
        Assert.Equal((1, 1, 1), (Kinds(still, Attributes), Kinds(still, Skills), Kinds(still, Masteries)));
        var free = Built(state, Request(state, 1, new()));
        Assert.True(Kinds(free, Attributes) > 1 && Kinds(free, Skills) > 1 && Kinds(free, Masteries) > 1);
        var zero = Built(state, Request(state, 1, new(0, 0, 0)));
        Assert.Equal(JsonSerializer.Serialize(still.Candidates), JsonSerializer.Serialize(zero.Candidates));
    }

    [Fact]
    public void OneCategoryNeverTouchesTheOthers()
    {
        var state = State();
        var still = Built(state, Request(state, 0, new())).Candidates;
        void Only(GenerationQuickVariability own, bool attributes, bool skills, bool masteries)
        {
            var rows = Built(state, Request(state, 0, own)).Candidates;
            Assert.Equal((attributes, skills, masteries), (!rows.Select(Attributes).SequenceEqual(still.Select(Attributes)),
                !rows.Select(Skills).SequenceEqual(still.Select(Skills)), !rows.Select(Masteries).SequenceEqual(still.Select(Masteries))));
        }
        Only(new(Attributes: 1), true, false, false);
        Only(new(Skills: 1), false, true, false);
        Only(new(Masteries: 1), false, false, true);
        // Zero em tudo não desliga sorteio que a receita pediu à parte.
        var genetics = Built(state, Request(state, 0, new()) with { Genetics = new(StockRange: new(8000, 12000)), LevelChoices = [new(1, 1), new(4, 1)] }).Candidates;
        Assert.True(genetics.Select(row => row.Genetics!.EnergyStock).Distinct().Count() > 1 && genetics.Select(row => row.Level).Distinct().Count() == 2);
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.5)]
    [InlineData(1)]
    public void SkillVariabilityIsTheShareOfFreePointsLeftToTheDraw(double value)
    {
        var state = State();
        var limits = new GenerationQuickLimits(Skills: [new("stealth", Minimum: 2), new("athletics", Weight: 6), new("medicine", Excluded: true)]);
        var request = Request(state, 0, new(Skills: (decimal)value)) with { Limits = limits };
        var result = Built(state, request);
        var still = Built(state, request with { VariabilityOverrides = new(Skills: 0) }).Candidates[0];
        var free = result.Budget.Skills - 2;
        var odds = GenerationQuickOdds.Build(state, Master, request).Value!.Skills;
        Assert.Equal((int)Math.Ceiling(free * value), odds.DrawnPoints);
        // Nada passa do máximo nem fura exclusão, e o orçamento é sempre o mesmo.
        Assert.All(result.Candidates, row =>
        {
            Assert.Equal(result.Budget.Skills, row.Skills.Sum(item => item.Points));
            Assert.Equal(0, row.Skills.Single(item => item.Id == "medicine").Points);
            Assert.True(row.Skills.Single(item => item.Id == "stealth").Points >= 2);
            // Dois sorteios só diferem no que foi sorteado.
            Assert.True(row.Skills.Zip(still.Skills, (a, b) => Math.Max(0, a.Points - b.Points)).Sum() <= odds.DrawnPoints);
        });
        Assert.Equal(result.Budget.Skills, odds.Skills.Sum(item => item.Mean), 6);
        var facts = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts;
        Assert.Equal(GenerationQuickFactOrigin.Drawn, facts.Single(item => item.Property == "skill:athletics").Origin);
        Assert.All(GenerationQuickExplanation.Build(state, Master, request with { VariabilityOverrides = new(Skills: 0) }).Value!.Candidates[0].Facts
            .Where(item => item.Property.StartsWith("skill:", StringComparison.Ordinal)), item => Assert.Equal(GenerationQuickFactOrigin.Determined, item.Origin));
    }

    [Fact]
    public void TheOddsOfAPartialDrawMatchWhatTheEngineDraws()
    {
        var state = State();
        var request = Request(state, 0, new(Skills: .4m)) with { Quantity = 20, Limits = new(Skills: [new("athletics", Weight: 5)]) };
        var chance = GenerationQuickOdds.Build(state, Master, request).Value!.Skills.Skills.Single(item => item.Id == "athletics");
        var points = Enumerable.Range(1, 150).SelectMany(seed => Built(state, request with { Seed = $"{seed}" }).Candidates)
            .Select(row => row.Skills.Single(item => item.Id == "athletics").Points).ToArray();
        Assert.InRange(points.Average(), chance.Mean - .1, chance.Mean + .1);
        Assert.InRange(points.Count(value => value == 10) / (double)points.Length, chance.AtMaximum - .04, chance.AtMaximum + .04);
    }

    [Fact]
    public void MasteryWeightsStillLeadWhenMasteriesVary()
    {
        var state = State();
        var request = Request(state, 0, new(Masteries: 1)) with { Limits = new(Masteries: [new("shields", 1000)]) };
        Assert.All(Built(state, request).Candidates, row => Assert.Equal(5, row.Masteries!.Single(item => item.Id == "shields").Rank));
        var facts = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts;
        Assert.Equal(GenerationQuickFactOrigin.WeightsDrawn, facts.Single(item => item.Property == "mastery:shields").Origin);
        Assert.Equal(GenerationQuickFactOrigin.Determined, GenerationQuickExplanation.Build(state, Master, request with { VariabilityOverrides = new() })
            .Value!.Candidates[0].Facts.Single(item => item.Property == "mastery:shields").Origin);
        // Pouca variabilidade quase não mexe em quem tem peso; muita mexe.
        int Ranks(decimal value) => Kinds(Built(state, Request(state, 0, new(Masteries: value)) with { Limits = new(Masteries: [new("shields", 8)]) }),
            row => $"{row.Masteries!.Single(item => item.Id == "shields").Rank}");
        Assert.True(Ranks(.01m) == 1 && Ranks(1) > 1);
    }

    [Fact]
    public void TheExplanationOfAttributesFollowsTheirOwnVariability()
    {
        var state = State();
        GenerationQuickFactOrigin[] Origins(decimal general, decimal own) => [.. GenerationQuickExplanation.Build(state, Master, Request(state, general, new(Attributes: own)))
            .Value!.Candidates[0].Facts.Where(item => item.Property.StartsWith("attribute:", StringComparison.Ordinal)).Select(item => item.Origin)];
        Assert.All(Origins(1, 0), origin => Assert.Equal(GenerationQuickFactOrigin.Determined, origin));
        Assert.All(Origins(0, 1), origin => Assert.Equal(GenerationQuickFactOrigin.WeightsDrawn, origin));
    }

    [Fact]
    public void ZeroRefusesARerollButKeepsAnExactManualRedistribution()
    {
        var state = State();
        var request = Request(state, 1, new(0, 0, 0));
        var row = Built(state, request).Candidates[0];
        Result<GenerationQuickResult> With(GenerationQuickStageSeed seed) => GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [seed] });
        Assert.Equal("generation_stage_attributes_no_variability", With(new(0, AttributesSeed: "7")).Error);
        Assert.Equal("generation_stage_skills_no_variability", With(new(0, SkillsSeed: "7")).Error);
        Assert.Equal("generation_stage_skills_no_variability", With(new(0, SkillsSeed: "7", SkillPins: [new("stealth", 1)])).Error);
        Assert.Equal("generation_stage_masteries_no_variability", With(new(0, MasteriesSeed: "7")).Error);
        Assert.Equal("generation_stage_masteries_no_variability", With(new(0, MasteriesSeed: "7", MasteryPins: [new("shields", 1)])).Error);
        var skills = row.Skills.Select(item => new GenerationQuickSkillPin(item.Id, item.Points)).ToArray();
        var from = Array.FindIndex(skills, pin => pin.Points > 0);
        var to = Array.FindIndex(skills, pin => pin.Points < 10 && pin.Id != skills[from].Id);
        skills[from] = skills[from] with { Points = skills[from].Points - 1 };
        skills[to] = skills[to] with { Points = skills[to].Points + 1 };
        var moved = With(new(0, SkillsSeed: "7", SkillPins: skills)).Value!.Candidates[0];
        Assert.Equal(skills.Select(pin => pin.Points), moved.Skills.Select(item => item.Points));
        var ranks = SheetCatalog.Masteries.Where(group => group.Conventional)
            .Select(group => new GenerationQuickMasteryPin(group.Id, row.Masteries!.SingleOrDefault(item => item.Id == group.Id)?.Rank ?? 0)).ToArray();
        Assert.Equal(Masteries(row), Masteries(With(new(0, MasteriesSeed: "7", MasteryPins: ranks)).Value!.Candidates[0]));
        // Regenerar com variabilidade usa só a seed da etapa.
        var open = request with { VariabilityOverrides = new(0, 1, 1) };
        var again = GenerationQuickPreview.Build(state, Master, open with { SeedOverrides = [new(0, "7", "7")] }).Value!;
        Assert.NotEqual(Skills(Built(state, open).Candidates[0]), Skills(again.Candidates[0]));
        Assert.NotEqual(Masteries(Built(state, open).Candidates[0]), Masteries(again.Candidates[0]));
        Assert.Equal(Attributes(row), Attributes(again.Candidates[0]));
    }

    [Fact]
    public void ValuesOutsideTheScaleAreRefused()
    {
        var state = State();
        foreach (var bad in new GenerationQuickVariability[] { new(-.01m), new(1.01m), new(Skills: -1), new(Skills: 2), new(Masteries: -1), new(Masteries: 2) })
            Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, Request(state, 0, bad)).Error);
    }

    [Fact]
    public void ACompositePartUsesTheVariabilityOfItsOwnRecipe()
    {
        var state = State();
        var recipe = new GenerationTemplateRecipe(2, 1, 10000, 0, 0, [], [], VariabilityOverrides: new(Skills: 1));
        var part = GenerationComposites.Build(state, Master, new(state.Revision, "42", [new("Vila", 6, recipe)])).Value!.Groups[0].Parts[0].Preview!;
        Assert.Equal(new GenerationQuickVariability(Skills: 1), part.VariabilityOverrides);
        Assert.Equal((1, 1), (Kinds(part, Attributes), Kinds(part, Masteries)));
        Assert.True(Kinds(part, Skills) > 1);
    }

    [PostgresFact]
    public async Task TheChoiceSurvivesDraftCopyRevalidationAndConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Variability", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await GenerationDraftPersistenceTests.State(store, campaign)).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await GenerationDraftPersistenceTests.State(store, campaign);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 2, 1, 10000, .25m, VariabilityOverrides: new(Skills: .5m, Masteries: 1));
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "A"), new(1, false, true, false, "B")];
        var id = Guid.NewGuid();
        Task<Result<GenerationQuickDraftResult>> Save(long revision, GenerationQuickRequest sent) =>
            drafts.Save(campaign, gm, new(id, revision, GenerationQuickPreview.Version, 1, sent, review, SheetRules.MasteryBudgetVersion));
        var saved = await Save(0, recipe);
        Assert.True(saved.IsSuccess, saved.Error);
        Assert.Equal(recipe.VariabilityOverrides, saved.Value!.Preview.VariabilityOverrides);
        Assert.Equal("generation_quick_draft_revalidation_required", (await Save(1, recipe with { VariabilityOverrides = null })).Error);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await GenerationDraftPersistenceTests.State(store, campaign);
        var expected = JsonSerializer.Serialize(saved.Value.Preview with { CampaignRevision = state.Revision });
        Assert.Equal(expected, JsonSerializer.Serialize((await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision)).Value!.Preview));
        Assert.Equal(expected, JsonSerializer.Serialize((await drafts.Revalidate(campaign, gm, id, new(1, state.Revision))).Value!.Preview));
        var ready = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, id, new(2, state.Revision, review));
        Assert.True(ready.IsSuccess, ready.Error);
        var prepared = await new GenerationStarterConfirmation(store, TimeProvider.System).Prepare(campaign, gm, id, new(2, state.Revision, review));
        Assert.True(prepared.IsSuccess, prepared.Error);
    }
}
