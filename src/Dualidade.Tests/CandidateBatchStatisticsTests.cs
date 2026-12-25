using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateBatchStatisticsTests
{
    private static EvaluationReference Reference() => new("scenario", "v1", "fixture", EvaluationHorizon.Immediate);
    private static BatchMetricObservation Observation(string id, decimal? value, MetricCoverage coverage = MetricCoverage.Complete,
        string metric = "hp", string source = "fixture") => new(id, new(metric, "points", Reference(), value, coverage, source));

    [Fact]
    public void SummaryUsesMeasuredDenominatorAndDoesNotImputeUnknown()
    {
        var stats = CandidateBatchStatistics.Summarize([Observation("a", 0), Observation("b", 10), Observation("c", 20),
            Observation("d", null, MetricCoverage.Unknown), Observation("e", 100, MetricCoverage.Partial)]);
        Assert.Equal(5, stats.Total);
        Assert.Equal(3, stats.Measured);
        Assert.Equal(2, stats.UnknownOrPartial);
        Assert.Equal(10d, stats.Mean!.Value, 10);
        Assert.Equal(10d, stats.Median!.Value, 10);
        Assert.Equal(Math.Sqrt(200d / 3), stats.PopulationDeviation!.Value, 10);
        Assert.Equal(1d, stats.P05!.Value, 10);
        Assert.Equal(19d, stats.P95!.Value, 10);
    }

    [Fact]
    public void EmptyAndIncompatibleContextsAreExplicitlyUnavailable()
    {
        var empty = CandidateBatchStatistics.Summarize([new("a", null)]);
        Assert.Null(empty.Mean);
        Assert.Equal("batch_metric_unavailable", empty.Diagnostic);
        var incompatible = CandidateBatchStatistics.Summarize([Observation("a", 10), Observation("b", 20, source: "other")]);
        Assert.Null(incompatible.Mean);
        Assert.Equal("batch_metric_context_differs", incompatible.Diagnostic);
    }

    [Fact]
    public void CorrelationPairsByIdentityNotByPositionAndRejectsConstantMetric()
    {
        BatchMetricObservation[] a = [Observation("a", 1), Observation("b", 2), Observation("c", 3), new("d", null)];
        BatchMetricObservation[] b = [Observation("c", 2, metric: "energy"), Observation("a", 6, metric: "energy"),
            Observation("b", 4, metric: "energy"), Observation("e", 10, metric: "energy")];
        var result = CandidateBatchStatistics.Correlate(a, b);
        Assert.Equal(5, result.Total);
        Assert.Equal(3, result.Paired);
        Assert.Equal(-1d, result.Pearson!.Value, 10);
        Assert.Null(CandidateBatchStatistics.Correlate(a, [Observation("a", 1), Observation("b", 1)]).Pearson);
    }

    [Fact]
    public void TopNPreservesUnselectedAndDoesNotRankPartialValues()
    {
        var selection = CandidateBatchStatistics.TopMetric([Observation("b", 10), Observation("a", 10),
            Observation("c", 1000, MetricCoverage.Partial), new("d", null), Observation("e", 5)], 1);
        Assert.Equal(["a"], selection.Selected);
        Assert.Equal(["b", "c", "d", "e"], selection.Remaining);
        Assert.Equal(["c", "d"], selection.Unranked);
        Assert.Equal("batch_ranking_partial_population", selection.Diagnostic);
    }

    [Fact]
    public void PowerIndexNeverPromotesLossOfCoverageAndRefusesMixedProfiles()
    {
        var reference = Reference();
        DimensionMetric offense = new(EvaluationDimension.Offense, new("offense", "points", reference, 80, MetricCoverage.Complete, "fixture"));
        DimensionMetric defense = new(EvaluationDimension.Defense, new("defense", "points", reference, 20, MetricCoverage.Complete, "fixture"));
        var profile = new PowerIndexProfile("ip", "v1", "reference-v1", PowerIndexContext.Conventional,
            [new(offense.Address, "points", EvaluationDimension.Offense, "o", 1, 100),
             new(defense.Address, "points", EvaluationDimension.Defense, "d", 1, 100)], .5m, 100);
        var campaign = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var a = CandidatePowerIndex.Evaluate(new(campaign, 1, "a"), profile, [offense, defense]).Value!;
        var b = CandidatePowerIndex.Evaluate(new(campaign, 1, "b"), profile, [offense]).Value!;
        Assert.Equal(50m, a.Score);
        Assert.Equal(80m, b.Score);
        var result = CandidateBatchStatistics.TopPowerIndex(new Dictionary<string, PowerIndexAssessment?> { ["a"] = a, ["b"] = b }, 1);
        Assert.Equal(["a"], result.Selected);
        Assert.Equal(["b"], result.Unranked);
        var utility = new CandidateUtilityProfile("fixture", "v1", EvaluationArchetype.Balanced, profile.Metrics, .5m);
        var byUtility = CandidateBatchStatistics.TopUtility(new Dictionary<string, IReadOnlyList<DimensionMetric>>
        {
            ["a"] = [offense, defense],
            ["b"] = [offense]
        }, utility, 1);
        Assert.Equal(["a"], byUtility.Selected);
        Assert.Equal(["b"], byUtility.Unranked);
        var changed = CandidatePowerIndex.Evaluate(new(campaign, 1, "b"), profile with { Version = "v2" }, [offense, defense]).Value!;
        result = CandidateBatchStatistics.TopPowerIndex(new Dictionary<string, PowerIndexAssessment?> { ["a"] = a, ["b"] = changed }, 1);
        Assert.Empty(result.Selected);
        Assert.Equal("batch_power_index_context_differs", result.Diagnostic);
    }
}
