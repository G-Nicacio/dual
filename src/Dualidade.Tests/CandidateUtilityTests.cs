using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateMechanicalEvaluationTests;

namespace Dualidade.Tests;

public sealed class CandidateUtilityTests
{
    [Fact]
    public void CounterfactualShowsIndirectDamageGainWithoutCountingPrecisionTwice()
    {
        var build = Preview();
        var before = Vector(CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 1), Scenario(22)));
        var after = Vector(CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 8), Scenario(22)));
        var profile = Profile("offense", "attack.expected", EvaluationDimension.Offense, "hp", 20);
        var result = CandidateUtility.Compare(before, after, profile, 2, "attribute point").Value!;
        Assert.True(result.Comparable);
        Assert.True(result.UtilityDelta > 0);
        Assert.Equal(result.UtilityDelta / 2, result.ReturnPerCostUnit);
        Assert.True(result.Effects.Single(item => item.Address.Id == "attack.hit").Difference > 0);
        Assert.Equal(0, result.Effects.Single(item => item.Address.Id == "attack.raw-max").Difference);
        var duplicated = profile with
        {
            Weights = [profile.Weights[0], new(new("attack.hit", Reference()), "probability", EvaluationDimension.Accuracy, "attack-yield", 1, 1)]
        };
        Assert.Equal("invalid_metric_contract_or_duplicate_benefit", CandidateUtility.Evaluate(after, duplicated).Error);
    }

    [Fact]
    public void UnknownMetricLowersCoverageWhereasMeasuredZeroIsARealValue()
    {
        var reference = Reference();
        var vector = new[]
        {
            new DimensionMetric(EvaluationDimension.Control, new("control", "turns", reference, null, MetricCoverage.Unknown, "rules")),
            new DimensionMetric(EvaluationDimension.Support, new("support", "hp", reference, 0, MetricCoverage.Complete, "rules"))
        };
        var profile = new CandidateUtilityProfile("custom", "v1", EvaluationArchetype.Custom,
            [new(new("control", reference), "turns", EvaluationDimension.Control, "control", 1, 2),
             new(new("support", reference), "hp", EvaluationDimension.Support, "support", 1, 20)], .5m);
        var result = CandidateUtility.Evaluate(vector, profile).Value!;
        Assert.Equal(.5m, result.Coverage);
        Assert.Equal(0, result.Score);
        Assert.Null(result.Metrics.Single(item => item.Weight.Dimension == EvaluationDimension.Control).Normalized);
        Assert.False(CandidateUtility.Compare(vector, [vector[0] with
        {
            Metric = vector[0].Metric with { Value = 2, Coverage = MetricCoverage.Complete }
        }, vector[1]], profile).Value!.Comparable);
    }

    [Fact]
    public void VersionedProfilesPreferTheirOwnDimensionsAndRejectAnotherScenario()
    {
        var a = new[] { Synthetic("damage", EvaluationDimension.Offense, 9), Synthetic("defense", EvaluationDimension.Defense, 3) };
        var b = new[] { Synthetic("damage", EvaluationDimension.Offense, 3), Synthetic("defense", EvaluationDimension.Defense, 9) };
        var offense = Profile("offense", "damage", EvaluationDimension.Offense, "fixture", 10);
        var defense = Profile("defense", "defense", EvaluationDimension.Defense, "fixture", 10) with
        {
            Archetype = EvaluationArchetype.Specialized
        };
        Assert.True(CandidateUtility.Compare(a, b, offense).Value!.UtilityDelta < 0);
        Assert.True(CandidateUtility.Compare(a, b, defense).Value!.UtilityDelta > 0);
        var changed = b.Select(item => item with { Metric = item.Metric with { Reference = Reference() with { Context = "different" } } }).ToArray();
        Assert.False(CandidateUtility.Compare(a, changed, defense).Value!.Comparable);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LosingDefenseCoverageCannotDemonstrateAnOverallImprovement(bool omitDefense)
    {
        var profile = CoverageRegressionProfile();
        var before = CoverageRegressionVector(true);
        var after = CoverageRegressionVector(false, omitDefense);
        var left = CandidateUtility.Evaluate(before, profile).Value!;
        var right = CandidateUtility.Evaluate(after, profile).Value!;
        Assert.Equal(.5m, left.Score);
        Assert.Equal(1m, left.Coverage);
        // A provisional mean over the measured subset is NOT comparable to a complete mean.
        Assert.Equal(.8m, right.Score);
        Assert.Equal(.5m, right.Coverage);
        Assert.Null(right.Metrics.Single(metric => metric.Weight.Dimension == EvaluationDimension.Defense).Normalized);
        var comparison = CandidateUtility.Compare(before, after, profile).Value!;
        Assert.False(comparison.Comparable);
        Assert.Null(comparison.UtilityDelta);
        Assert.Equal(0m, comparison.Effects.Single(effect => effect.Address.Id == "offense").Difference);
        Assert.Null(comparison.Effects.Single(effect => effect.Address.Id == "defense").Difference);
        Assert.Equal("evaluation_coverage_or_context_differs", comparison.Diagnostic);
    }

    internal static CandidateUtilityProfile CoverageRegressionProfile(double temperature = 0) =>
        new("coverage-regression", "v1", EvaluationArchetype.Optimized,
            [new(new("offense", Reference()), "fixture", EvaluationDimension.Offense, "offense", 1, 100),
             new(new("defense", Reference()), "fixture", EvaluationDimension.Defense, "defense", 1, 100)],
            MinimumCoverage: .5m, Temperature: temperature);

    internal static DimensionMetric[] CoverageRegressionVector(bool defenseKnown, bool omitDefense = false, decimal offense = 80)
    {
        var attack = Synthetic("offense", EvaluationDimension.Offense, offense);
        if (omitDefense)
            return [attack];
        var defense = Synthetic("defense", EvaluationDimension.Defense, 20);
        if (!defenseKnown)
            defense = defense with { Metric = defense.Metric with { Value = null, Coverage = MetricCoverage.Unknown } };
        return [attack, defense];
    }

    internal static CandidateUtilityProfile Profile(string id, string metric, EvaluationDimension dimension, string unit,
        decimal scale, double temperature = 0) => new(id, "v1", EvaluationArchetype.Optimized,
        [new(new(metric, Reference()), unit, dimension, "attack-yield", 1, scale)], Temperature: temperature);

    private static DimensionMetric Synthetic(string id, EvaluationDimension dimension, decimal value) =>
        new(dimension, new(id, "fixture", Reference(), value, MetricCoverage.Complete, "synthetic"));

    private static DimensionMetric[] Vector(IReadOnlyList<MechanicalMetric> metrics) => metrics.Select(metric =>
        new DimensionMetric(metric.Id == "attack.hit" ? EvaluationDimension.Accuracy : EvaluationDimension.Offense, metric)).ToArray();
}
