using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-048: evento raro, por candidato, só em receita que autoriza.
public sealed class GenerationExtremeSpecializationTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(CampaignState state, decimal? chance = 100, int quantity = 20) =>
        new(state.Revision, "42", quantity, 4, 1, 10000, .25m, ExtremeChance: chance);
    private static GenerationQuickResult Built(CampaignState state, GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static int[] Invested(GenerationQuickRow row) => row.Attributes.Select(item => item.Invested).ToArray();
    private static CandidateAttributes Raw(int level, decimal potential, IReadOnlyDictionary<AttributeKind, AttributePreference>? preferences = null)
    {
        var built = CandidateAttributeGeneration.Build(new("c", RacialOrigin.Human, CharacterClass.Martial, level, "Human"), new(potential, FixedEnergyStock: 0, Attributes: preferences), Seed(1), "r", 0);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static GenerationSeed Seed(ulong value) => new(value, GenerationSeed.CurrentAlgorithmVersion, "a", "b", "c");

    [Fact]
    public void WithoutAuthorizationNothingChangesAndWithoutTheEventTheCandidateIsTheSame()
    {
        var state = State();
        var plain = Built(state, Request(state, null));
        Assert.All(plain.Candidates, row => Assert.Null(row.Extreme));
        var json = JsonSerializer.Serialize(plain);
        Assert.DoesNotContain("Extreme", json);
        var rare = Built(state, Request(state, 20));
        Assert.Contains(rare.Candidates, row => row.Extreme is not null);
        Assert.Contains(rare.Candidates, row => row.Extreme is null);
        foreach (var row in rare.Candidates.Where(row => row.Extreme is null))
            Assert.Equal(JsonSerializer.Serialize(plain.Candidates[row.Slot]), JsonSerializer.Serialize(row));
        Assert.Equal(20, rare.ExtremeChance);
    }

    [Fact]
    public void TheFavoredAttributeReceivesNinetyToNinetyEightPercentAndTheBudgetIsKept()
    {
        var state = State();
        var plain = Built(state, Request(state, null));
        var all = Built(state, Request(state));
        Assert.All(all.Candidates, row =>
        {
            var extreme = row.Extreme!;
            Assert.Null(extreme.Problem);
            Assert.Equal(Invested(plain.Candidates[row.Slot]).Sum(), Invested(row).Sum());
            Assert.Equal(extreme.Free, Invested(row).Sum());
            Assert.Equal(extreme.Points, row.Attributes.Single(item => item.Kind == extreme.Kind).Invested);
            Assert.InRange(extreme.Points!.Value, .9m * extreme.Free, .98m * extreme.Free);
            // Naturais são do candidato comum: o evento só mexe no investido.
            Assert.Equal(plain.Candidates[row.Slot].Attributes.Select(item => (item.Natural, item.Cost)), row.Attributes.Select(item => (item.Natural, item.Cost)));
        });
        Assert.True(all.Candidates.Select(row => row.Extreme!.Kind).Distinct().Count() > 2);
        Assert.True(all.Candidates.Select(row => row.Extreme!.Points).Distinct().Count() > 5);
        Assert.Equal(JsonSerializer.Serialize(all), JsonSerializer.Serialize(Built(state, Request(state))));
    }

    [Fact]
    public void EveryWholeShareIsReachableAndNoneOutsideTheRange()
    {
        var original = Raw(4, 1);
        var free = original.Attributes.Sum(item => item.Allocation.InvestedPoints);
        var shares = Enumerable.Range(0, 20_000).Select(slot => ExtremeSpecialization.Apply(original, null, null, Seed(7), "r", (ulong)slot).Value.Outcome).ToArray();
        int least = (int)decimal.Ceiling(.9m * free), most = (int)decimal.Floor(.98m * free);
        Assert.Equal(Enumerable.Range(least, most - least + 1), shares.Select(item => item.Points!.Value).Distinct().Order());
        Assert.All(Enum.GetValues<AttributeKind>(), kind => Assert.InRange(shares.Count(item => item.Kind == kind), 3_000, 3_700));
    }

    [Fact]
    public void TheChanceIsTheConfiguredOneAndHasItsOwnStream()
    {
        foreach (var (percent, least, most) in new[] { (.5m, 420, 580), (50m, 49_300, 50_700) })
            Assert.InRange(Enumerable.Range(0, 100_000).Count(slot => ExtremeSpecialization.Occurs(percent, Seed(3), "r", (ulong)slot)), least, most);
        Assert.All(Enumerable.Range(0, 1000), slot => Assert.True(ExtremeSpecialization.Occurs(100, Seed(3), "r", (ulong)slot)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExtremeSpecialization.Occurs(0, Seed(3), "r", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExtremeSpecialization.Occurs(100.01m, Seed(3), "r", 0));
        // Quem tem o evento a 10% continua tendo a 50%, com o mesmo resultado.
        var state = State();
        var few = Built(state, Request(state, 10));
        var many = Built(state, Request(state, 50));
        Assert.All(few.Candidates.Where(row => row.Extreme is not null), row => Assert.Equal(JsonSerializer.Serialize(row), JsonSerializer.Serialize(many.Candidates[row.Slot])));
    }

    [Fact]
    public void TheArchetypeWeighsTheFavoredAttributeAndZeroWeightNeverWins()
    {
        var original = Raw(4, 1);
        AttributeKind Favored(IReadOnlyDictionary<AttributeKind, AttributePreference> weights, int slot) =>
            ExtremeSpecialization.Apply(original, weights, null, Seed(7), "r", (ulong)slot).Value.Outcome.Kind!.Value;
        var weights = Enum.GetValues<AttributeKind>().ToDictionary(kind => kind, _ => new AttributePreference(1));
        weights[AttributeKind.Strength] = new(5);
        weights[AttributeKind.Will] = new(0);
        var drawn = Enumerable.Range(0, 9_000).Select(slot => Favored(weights, slot)).ToArray();
        Assert.InRange(drawn.Count(kind => kind == AttributeKind.Strength), 4_800, 5_200);
        Assert.DoesNotContain(AttributeKind.Will, drawn);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(1000, true)]
    public void SmallBudgetsAreReportedInsteadOfForced(int free, bool possible)
    {
        // Mínimos de força gastam quase tudo e deixam exatamente os pontos livres pedidos.
        var budget = Raw(4, 10).Attributes.Sum(item => item.Allocation.InvestedPoints);
        Assert.True(budget >= 1000, budget.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var preferences = new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Strength] = new(1, 10 + budget - free) };
        var original = Raw(4, 10, preferences);
        var (attributes, outcome) = ExtremeSpecialization.Apply(original, preferences, null, Seed(7), "r", 0).Value;
        Assert.Equal(free, outcome.Free);
        Assert.Equal(possible ? null : ExtremeSpecializationProblem.Budget, outcome.Problem);
        Assert.Equal(budget, attributes.Attributes.Sum(item => item.Allocation.InvestedPoints));
        if (possible)
            Assert.InRange(outcome.Points!.Value, (int)Math.Ceiling(.9m * free), (int)Math.Floor(.98m * free));
        else
        {
            Assert.Same(original, attributes);
            Assert.Null(outcome.Points);
            Assert.Null(outcome.Kind);
        }
    }

    [Fact]
    public void MaximumsMoveTheEventToWhoCanTakeItOrTurnItOff()
    {
        var state = State();
        var kinds = Enum.GetValues<AttributeKind>();
        var free = Built(state, Request(state)).Candidates[0].Extreme!.Free;
        GenerationQuickLimits Capped(int cap, params AttributeKind[] open) => new([.. kinds.Except(open).Select(kind => new GenerationQuickAttributeLimit(kind, null, 10 + cap))]);
        // Só a constituição pode passar do teto.
        var only = Built(state, Request(state) with { Limits = Capped(free / 2, AttributeKind.Constitution) });
        Assert.All(only.Candidates, row => { Assert.Null(row.Extreme!.Problem); Assert.Equal(AttributeKind.Constitution, row.Extreme.Kind); });
        // Ninguém pode: candidato comum, com os mesmos números de uma receita sem o evento.
        var blocked = Request(state) with { Limits = Capped(free / 2) };
        var none = Built(state, blocked);
        var plain = Built(state, blocked with { ExtremeChance = null });
        Assert.All(none.Candidates, row =>
        {
            Assert.Equal(ExtremeSpecializationProblem.Limits, row.Extreme!.Problem);
            Assert.Null(row.Extreme.Points);
            Assert.Equal(Invested(plain.Candidates[row.Slot]), Invested(row));
        });
        // Os outros precisam absorver a sobra: com um ponto de teto cada, cinco pontos, a parte do favorecido sobe até caber ou o evento não cabe.
        var tight = Built(state, Request(state) with { Limits = Capped(1, AttributeKind.Strength) }).Candidates[0];
        Assert.Equal(free - 5 <= Math.Floor(.98m * free) ? null : ExtremeSpecializationProblem.Limits, tight.Extreme!.Problem);
        if (tight.Extreme.Problem is null)
            Assert.True(tight.Extreme.Points >= free - 5);
    }

    [Fact]
    public void MinimumsAreNotFreePointsAndStayGuaranteed()
    {
        var state = State();
        var built = Built(state, Request(state) with { Limits = new([new(AttributeKind.Will, 30, null)]) });
        Assert.All(built.Candidates, row =>
        {
            Assert.Null(row.Extreme!.Problem);
            Assert.Equal(Invested(row).Sum() - 20, row.Extreme.Free);
            Assert.True(row.Attributes.Single(item => item.Kind == AttributeKind.Will).Invested >= 20);
            var own = row.Extreme.Kind == AttributeKind.Will ? 20 : 0;
            Assert.Equal(row.Extreme.Points + own, row.Attributes.Single(item => item.Kind == row.Extreme.Kind).Invested);
        });
        Assert.Contains(built.Candidates, row => row.Extreme!.Kind == AttributeKind.Will);
    }

    [Fact]
    public void RegeneratingKeepsTheEventAndLocksAlwaysWin()
    {
        var state = State();
        // Potencial alto deixa pontos bastantes fora do favorecido para o novo sorteio aparecer.
        var request = Request(state, quantity: 1) with { Potential = 10 };
        var before = Built(state, request).Candidates[0];
        var favored = before.Extreme!.Kind!.Value;
        GenerationQuickRow With(params GenerationQuickAttributePin[] pins) => Built(state, request with
        { SeedOverrides = [new(0, AttributesSeed: "99", AttributePins: pins.Length == 0 ? null : pins)] }).Candidates[0];
        var again = With();
        Assert.Equal(before.Extreme, again.Extreme);
        Assert.NotEqual(Invested(before), Invested(again));

        // Com chance parcial, regenerar também não cria nem desfaz o evento de ninguém.
        var some = Request(state, 50, 20) with { Potential = 10 };
        var drawn = Built(state, some);
        var redrawn = Built(state, some with { SeedOverrides = [.. Enumerable.Range(0, 20).Select(slot => new GenerationQuickStageSeed(slot, AttributesSeed: "99"))] });
        Assert.InRange(drawn.Candidates.Count(row => row.Extreme is not null), 1, 19);
        Assert.Equal(drawn.Candidates.Select(row => row.Extreme), redrawn.Candidates.Select(row => row.Extreme));

        // Travar o favorecido no valor dele preserva o evento.
        Assert.Equal(before.Extreme, With(new GenerationQuickAttributePin(favored, before.Extreme.Points!.Value)).Extreme);
        // Travar outro tira esses pontos da conta, sem mudar o favorecido.
        var other = Enum.GetValues<AttributeKind>().First(kind => kind != favored);
        var locked = With(new GenerationQuickAttributePin(other, 30));
        Assert.Equal(30, locked.Attributes.Single(item => item.Kind == other).Invested);
        Assert.Equal(favored, locked.Extreme!.Kind);
        Assert.Equal(before.Extreme.Free - 30, locked.Extreme.Free);
        Assert.InRange(locked.Extreme.Points!.Value, .9m * locked.Extreme.Free, .98m * locked.Extreme.Free);
        // Travar o favorecido fora da faixa vale mais que o evento, e a linha diz por quê.
        var refused = With(new GenerationQuickAttributePin(favored, 10));
        Assert.Equal(10, refused.Attributes.Single(item => item.Kind == favored).Invested);
        Assert.Equal((favored, ExtremeSpecializationProblem.Locks, (int?)null), (refused.Extreme!.Kind!.Value, refused.Extreme.Problem!.Value, refused.Extreme.Points));
        // As seis travas são uma redistribuição do mestre, seguida à risca.
        var total = Invested(before).Sum();
        var manual = Enum.GetValues<AttributeKind>().Select((kind, index) => new GenerationQuickAttributePin(kind, index == 0 ? total - 5 * (total / 6) : total / 6)).ToArray();
        var redistributed = With(manual);
        Assert.Equal(manual.Select(pin => pin.Invested), Invested(redistributed));
        Assert.Equal(ExtremeSpecializationProblem.Locks, redistributed.Extreme!.Problem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100.5)]
    public void ChancesOutsideTheRangeAreRefused(double chance)
    {
        var state = State();
        Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, Request(state, (decimal)chance)).Error);
    }

    [Fact]
    public void ExceptionalPlansAreRefusedAndMasterGrantsAreRespected()
    {
        var state = State();
        Assert.Equal("generation_extreme_plan_unsupported", GenerationQuickPreview.Build(state, Master, Request(state, quantity: 1) with
        { InitialImmortals = [new(0, "Momento", "Fonte", 30, true)] }).Error);
        var granted = Built(state, Request(state, quantity: 1) with { InitialNaturals = [new(Guid.NewGuid(), 0, AttributeKind.Will, 20, 20, "mestre")] }).Candidates[0];
        Assert.Equal(20, granted.Attributes.Single(item => item.Kind == AttributeKind.Will).Natural);
        Assert.Null(granted.Extreme!.Problem);
    }

    // Pesos iguais são preferência, não trava: o evento autorizado acontece, e limite de verdade continua valendo mais.
    [Fact]
    public void EqualWeightsPreferBalanceWithoutBlockingAnAuthorizedEvent()
    {
        var state = State();
        GenerationQuickRequest With(decimal? chance, int? maximum, params int?[] weights) => Request(state, chance) with
        { Limits = new([.. weights.Select((weight, kind) => new GenerationQuickAttributeLimit((AttributeKind)kind, Minimum: 1, Maximum: maximum, Weight: weight))]) };
        foreach (var weights in new int?[][] { [1, 1, 1, 1, 1, 1], [7, 7, 7, 7, 7, 7], [1, 1, 1, 1, 1, 2], [1, 1, 1, 1, 1, null], [1, 1, 1, 1, 1] })
        {
            var rows = Built(state, With(100, null, weights)).Candidates;
            Assert.All(rows, row => Assert.True(row.Extreme is { Problem: null } extreme && extreme.Points >= extreme.Free * .9 && extreme.Points <= extreme.Free * .98));
            // Sem autorização, nunca acontece.
            Assert.All(Built(state, With(null, null, weights)).Candidates, row => Assert.Null(row.Extreme));
        }
        Assert.True(GenerationQuickOdds.Build(state, Master, With(.5m, null, 1, 1, 1, 1, 1, 1)).IsSuccess);
        // Máximo digitado é restrição: o evento sai, não cabe, e a ficha diz que não foi cumprido.
        Assert.All(Built(state, With(100, Built(state, Request(state)).Candidates[0].Extreme!.Free / 2, 1, 1, 1, 1, 1, 1)).Candidates, row => Assert.NotNull(row.Extreme!.Problem));
        // Escrever o equilíbrio não muda os números de quem não pediu o evento.
        var plain = Built(state, Request(state, null) with { Limits = new([.. Enumerable.Range(0, 6).Select(kind => new GenerationQuickAttributeLimit((AttributeKind)kind, Weight: 1))]) });
        Assert.Equal(Built(state, Request(state, null)).Candidates.Select(Invested), plain.Candidates.Select(Invested));
    }

    [Fact]
    public void TheOddsSayWhetherTheEventFits()
    {
        var state = State();
        GenerationQuickExtremeOdds? Odds(GenerationQuickRequest request)
        {
            var odds = GenerationQuickOdds.Build(state, Master, request);
            Assert.True(odds.IsSuccess, odds.Error);
            return odds.Value!.Extreme;
        }
        Assert.Null(Odds(Request(state, null)));
        Assert.Equal(new(.5m, GenerationQuickOddsStatus.Feasible), Odds(Request(state, .5m)));
        var budget = Built(state, Request(state, null)).Candidates[0].Attributes.Sum(item => item.Invested);
        var tight = Request(state, .5m) with { Limits = new([new(AttributeKind.Strength, 10 + budget - 5, null)]) };
        Assert.Equal(new(.5m, GenerationQuickOddsStatus.Excluded), Odds(tight));
        // Com Potencial 1 sobram 5 pontos; com 2, muitos: depende de qual sair.
        Assert.Equal(new(.5m, GenerationQuickOddsStatus.Unknown), Odds(tight with { Genetics = new([new(1, 1), new(2, 1)]) }));
        Assert.Equal(new(.5m, GenerationQuickOddsStatus.Excluded), Odds(Request(state, .5m) with { Limits = new([new(AttributeKind.Strength, 10 + budget + 5, null)]) }));
    }

    [Fact]
    public void TheExplanationNamesTheEventOnlyOnTheFavoredAttribute()
    {
        var state = State();
        var request = Request(state, quantity: 1);
        var favored = Built(state, request).Candidates[0].Extreme!.Kind!.Value;
        var facts = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts.Where(fact => fact.Property.StartsWith("attribute:", StringComparison.Ordinal)).ToArray();
        Assert.Equal($"attribute:{(int)favored}", Assert.Single(facts, fact => fact.Origin == GenerationQuickFactOrigin.ExtremeEvent).Property);
        Assert.All(facts.Where(fact => fact.Property != $"attribute:{(int)favored}"), fact => Assert.Equal(GenerationQuickFactOrigin.WeightsDrawn, fact.Origin));
        var blocked = GenerationQuickExplanation.Build(state, Master, request with
        { SeedOverrides = [new(0, AttributesSeed: "99", AttributePins: [new(favored, 10, GenerationPinOrigin.Manual)])] }).Value!.Candidates[0].Facts;
        Assert.DoesNotContain(blocked, fact => fact.Origin == GenerationQuickFactOrigin.ExtremeEvent);
        Assert.Equal(GenerationQuickFactOrigin.Manual, blocked.Single(fact => fact.Property == $"attribute:{(int)favored}").Origin);
        // Travar quase tudo noutro atributo também impede o evento, e aí o favorecido, sem trava, é explicado pelo sorteio comum.
        var other = Enum.GetValues<AttributeKind>().First(kind => kind != favored);
        var starved = request with { SeedOverrides = [new(0, AttributesSeed: "99", AttributePins: [new(other, Invested(Built(state, request).Candidates[0]).Sum() - 3, GenerationPinOrigin.Manual)])] };
        Assert.Equal((favored, ExtremeSpecializationProblem.Locks), (Built(state, starved).Candidates[0].Extreme!.Kind!.Value, Built(state, starved).Candidates[0].Extreme!.Problem!.Value));
        Assert.Equal(GenerationQuickFactOrigin.WeightsDrawn, GenerationQuickExplanation.Build(state, Master, starved).Value!.Candidates[0].Facts
            .Single(fact => fact.Property == $"attribute:{(int)favored}").Origin);
    }

    [Fact]
    public void TheCompositeBatchCarriesTheChance()
    {
        var state = State();
        var recipe = new GenerationTemplateRecipe(2, 1, 10000, 0, 0, [], [], ExtremeChance: 100);
        var part = GenerationComposites.Build(state, Master, new(state.Revision, "7", [new("Guarda", 3, recipe)])).Value!.Groups[0].Parts[0].Preview!;
        Assert.Equal(100, part.ExtremeChance);
        Assert.All(part.Candidates, row => Assert.NotNull(row.Extreme));
    }

    [PostgresFact]
    public async Task TheChoiceSurvivesDraftCopyRevalidationAndConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Extreme", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await GenerationDraftPersistenceTests.State(store, campaign)).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await GenerationDraftPersistenceTests.State(store, campaign);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 2, 1, 10000, .25m, ExtremeChance: 100);
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "A"), new(1, false, true, false, "B")];
        var id = Guid.NewGuid();
        Task<Result<GenerationQuickDraftResult>> Save(long revision, GenerationQuickRequest sent) =>
            drafts.Save(campaign, gm, new(id, revision, GenerationQuickPreview.Version, 1, sent, review, SheetRules.MasteryBudgetVersion));
        var saved = await Save(0, recipe);
        Assert.True(saved.IsSuccess, saved.Error);
        Assert.All(saved.Value!.Preview.Candidates, row => Assert.Null(row.Extreme!.Problem));
        Assert.Equal("generation_quick_draft_revalidation_required", (await Save(1, recipe with { ExtremeChance = null })).Error);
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
