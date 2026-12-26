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
}
