using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-024: estoque verdadeiro sorteado em triângulo dentro da faixa escolhida.
public sealed class GenerationStockPresetTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(CampaignState state, GenerationQuickStockRange range, int level = 1) =>
        new(state.Revision, "42", 20, level, 1, 10000, .25m, Genetics: new(StockRange: range));
    private static decimal[] Stocks(CampaignState state, GenerationQuickRequest request, int batches) => [.. Enumerable.Range(1, batches)
        .SelectMany(seed => GenerationQuickPreview.Build(state, Master, request with { Seed = $"{seed}" }).Value!.Candidates).Select(row => row.Genetics!.EnergyStock)];

    // Médias teóricas (a+b+c)/3 e a fração central conferidas contra o sorteio real, com seeds fixas.
    [Theory]
    [InlineData(1000, 3000, 5000)]
    [InlineData(5000, 7000, 8000)]
    [InlineData(8000, 10000, 12000)]
    [InlineData(12000, 14000, 20000)]
    [InlineData(20000, 25000, 40000)]
    [InlineData(40000, 50000, 100000)]
    public void EveryApprovedRangeStaysInsideAndFollowsTheTriangle(long minimum, long mode, long maximum)
    {
        var state = State();
        var drawn = Stocks(state, Request(state, new(minimum, maximum, mode)), 100);
        Assert.All(drawn, value => Assert.True(value >= minimum && value <= maximum && value == decimal.Truncate(value)));
        double a = minimum, c = mode, b = maximum, mean = (a + b + c) / 3;
        var deviation = Math.Sqrt((a * a + b * b + c * c - a * b - a * c - b * c) / 18);
        Assert.InRange((double)drawn.Average(), mean - 4 * deviation / Math.Sqrt(drawn.Length), mean + 4 * deviation / Math.Sqrt(drawn.Length));
        var below = (c - a) / (b - a);
        Assert.InRange(drawn.Count(value => value < mode) / (double)drawn.Length, below - .05, below + .05);
    }

    [Fact]
    public void TheCommonRangeConcentratesWhereTheUniformDoesNot()
    {
        var state = State();
        double Middle(GenerationQuickStockRange range) => Stocks(state, Request(state, range), 100).Count(value => value is >= 9000 and <= 11000) / 2000d;
        Assert.InRange(Middle(new(8000, 12000, 10000)), .71, .79);
        Assert.InRange(Middle(new(8000, 12000)), .45, .55);
    }

    [Fact]
    public void LevelNeverRedrawsTheStockAndTheRecipeReproducesIt()
    {
        var state = State();
        var range = new GenerationQuickStockRange(8000, 12000, 10000);
        var low = GenerationQuickPreview.Build(state, Master, Request(state, range)).Value!;
        var high = GenerationQuickPreview.Build(state, Master, Request(state, range, 4)).Value!;
        Assert.Equal(low.Candidates.Select(row => row.Genetics!.EnergyStock), high.Candidates.Select(row => row.Genetics!.EnergyStock));
        Assert.All(low.Candidates.Zip(high.Candidates), pair => Assert.True(pair.Second.ProvisionalResources.Reserve > pair.First.ProvisionalResources.Reserve));
        Assert.Equal(JsonSerializer.Serialize(low), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, Request(state, range)).Value));
        Assert.Equal(new GenerationQuickStockOdds(8000, 12000, GenerationQuickOddsStatus.Feasible, 10000), GenerationQuickOdds.Build(state, Master, Request(state, range)).Value!.Stock);
        var fact = GenerationQuickExplanation.Build(state, Master, Request(state, range)).Value!.Candidates[0].Facts.Single(item => item.Property == "stock");
        Assert.Equal([(GenerationQuickFactParameter.Minimum, 8000m), (GenerationQuickFactParameter.Mode, 10000m), (GenerationQuickFactParameter.Maximum, 12000m)],
            fact.Parameters.Select(item => (item.Kind, item.Value!.Value)));
    }

    [Fact]
    public void ModeIsOptionalMustFitTheRangeAndAFixedRangeNeedsNoDraw()
    {
        var state = State();
        foreach (var bad in new GenerationQuickStockRange[] { new(5, 9, 4), new(5, 9, 10), new(9, 5, 7) })
            Assert.Equal("invalid_generation_quick_genetics", GenerationQuickPreview.Build(state, Master, Request(state, bad)).Error);
        Assert.All(GenerationQuickPreview.Build(state, Master, Request(state, new(7, 7, 7))).Value!.Candidates, row => Assert.Equal(7, row.Genetics!.EnergyStock));
        foreach (var edge in new long[] { 5, 9 })
            Assert.All(Stocks(state, Request(state, new(5, 9, edge)), 5), value => Assert.InRange(value, 5, 9));
        // Sem moda, a receita antiga continua com o mesmo formato.
        Assert.DoesNotContain("Mode", JsonSerializer.Serialize(new GenerationQuickStockRange(1, 2)));
    }

    [Fact]
    public void ChangingOnlyTheRemainingShareIsADifferentInitialState()
    {
        var state = new GenerationQuickInitialState(HpShare: new(75m, "preset"), EnergyShare: new(50m, "preset"));
        Assert.Equal(state, new GenerationQuickInitialState(HpShare: new(75m, "preset"), EnergyShare: new(50m, "preset")));
        Assert.NotEqual(state, state with { HpShare = new(50m, "preset") });
        Assert.NotEqual(state, state with { EnergyShare = null });
    }

    // D09-022: as mesmas formas do núcleo, agora digitadas pelo mestre. Os alvos são contas fechadas de cada curva.
    [Fact]
    public void NormalLognormalAndMixtureDrawTheShapeTheyDescribe()
    {
        var state = State();
        decimal[] Draw(GenerationQuickStockRange range) => [.. Stocks(state, Request(state, range), 100)];
        double Share(decimal[] drawn, decimal low, decimal high) => drawn.Count(value => value >= low && value <= high) / (double)drawn.Length;
        // Um desvio para cada lado: 68,3% numa normal sem corte perceptível.
        var normal = Draw(new(0, 20000, 10000, GenerationStockCurve.Normal, 1000));
        Assert.InRange(Share(normal, 9000, 11000), .64, .73);
        // Lognormal de 100%: 68,3% entre a metade e o dobro do valor mais comum, e metade abaixo dele.
        var skewed = Draw(new(1, 1_000_000_000, 10000, GenerationStockCurve.Lognormal, 100));
        Assert.InRange(Share(skewed, 5000, 20000), .64, .73);
        Assert.InRange(Share(skewed, 0, 10000), .46, .54);
        Assert.True(skewed.Average() > 11000);
        // Mistura: um em cada quatro vem da faixa rara, e nada cai entre as duas.
        var mixed = Draw(new(8000, 12000, 10000, Mixture: new(3, [new(40000, 50000, 1)])));
        Assert.InRange(Share(mixed, 40000, 50000), .21, .29);
        Assert.Equal(1, Share(mixed, 8000, 12000) + Share(mixed, 40000, 50000));
        Assert.All(normal.Concat(skewed).Concat(mixed), value => Assert.Equal(decimal.Truncate(value), value));
        // Corte forte: nada acumula na ponta.
        var cut = Draw(new(10000, 10009, 10000, GenerationStockCurve.Normal, 1_000_000));
        Assert.All(cut, value => Assert.InRange(value, 10000, 10009));
        Assert.InRange(Share(cut, 10001, 10001), .07, .15);
    }

    [Fact]
    public void TheShapeIsReproducedExplainedAndRefusedWhenIncomplete()
    {
        var state = State();
        var range = new GenerationQuickStockRange(8000, 12000, 10000, GenerationStockCurve.Normal, 500, new(3, [new(40000, 50000, 1)]));
        var request = Request(state, range);
        Assert.Equal(JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, request).Value), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, JsonSerializer.Deserialize<GenerationQuickRequest>(JsonSerializer.Serialize(request))!).Value));
        var odds = GenerationQuickOdds.Build(state, Master, request).Value!.Stock!;
        Assert.Equal((GenerationStockCurve.Normal, 500L, GenerationQuickOddsStatus.Feasible), (odds.Curve!.Value, odds.Spread!.Value, odds.Status));
        Assert.Equal(JsonSerializer.Serialize(range.Mixture), JsonSerializer.Serialize(odds.Mixture));
        var fact = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts.Single(item => item.Property == "stock");
        Assert.Equal([8000m, 10000m, 12000m, 500m, 3m, 40000m, 50000m, 1m], fact.Parameters.Select(item => item.Value!.Value));
        foreach (var bad in new GenerationQuickStockRange[] { new(1, 9, Curve: GenerationStockCurve.Normal, Spread: 1), new(1, 9, 5, GenerationStockCurve.Normal), new(1, 9, 5, Spread: 1), new(1, 9, 5, (GenerationStockCurve)3, 1),
            new(0, 9, 5, GenerationStockCurve.Lognormal, 10), new(1, 9, 5, GenerationStockCurve.Lognormal, 1001), new(5, 5, 5, GenerationStockCurve.Normal, 1), new(1, 9, Mixture: new(0, [new(1, 2, 1)])),
            new(1, 9, Mixture: new(1, [])), new(1, 9, Mixture: new(1, [new(3, 2, 1)])), new(1, 9, Mixture: new(1, [new(1, 2, 0)])), new(1, 9, Mixture: new(1, [new(1, 2, 1), new(1, 2, 1), new(1, 2, 1), new(1, 2, 1)])) })
            Assert.Equal("invalid_generation_quick_genetics", GenerationQuickPreview.Build(state, Master, Request(state, bad)).Error);
        Assert.Equal("""{"Minimum":1,"Maximum":2,"Mode":1}""", JsonSerializer.Serialize(new GenerationQuickStockRange(1, 2, 1)));
    }
}
