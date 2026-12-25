using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum EvaluationDimension
{
    Offense, Accuracy, Defense, Sustainability, Movement, Control, Support, Utility, Versatility, ActionEconomy, Development,
    Disruption, Reliability, SelfAuthority, OtherCharacterAuthority, EnvironmentAuthority, RulesAuthority
}

public enum MetricNormalization { BoundedIncrease, BoundedDecrease, SaturatingIncrease }
public enum EvaluationArchetype { Balanced, Natural, Specialized, Optimized, Custom }

public sealed record MetricAddress(string Id, EvaluationReference Reference);
public sealed record DimensionMetric(EvaluationDimension Dimension, MechanicalMetric Metric)
{
    public MetricAddress Address => new(Metric.Id, Metric.Reference);
}

public sealed record MetricWeight(MetricAddress Address, string Unit, EvaluationDimension Dimension, string BenefitGroup,
    decimal Weight, decimal ReferenceValue, MetricNormalization Normalization = MetricNormalization.BoundedIncrease,
    bool AcceptPartial = false);

public sealed record CandidateUtilityProfile(string Id, string Version, EvaluationArchetype Archetype,
    IReadOnlyList<MetricWeight> Weights, decimal MinimumCoverage = 1, double Temperature = 0);

public sealed record EvaluatedMetric(MetricWeight Weight, DimensionMetric? Original, decimal? Normalized);
public sealed record EvaluationAggregate(decimal? Score, decimal Coverage, IReadOnlyList<EvaluatedMetric> Metrics);
public sealed record MetricChange(MetricAddress Address, decimal? Before, decimal? After, decimal? Difference);
public sealed record CounterfactualEvaluation(bool Comparable, decimal? UtilityDelta, IReadOnlyList<MetricChange> Effects,
    decimal? ReturnPerCostUnit, string? CostUnit, string? Diagnostic);

public static class CandidateUtility
{
    public static Result<EvaluationAggregate> Evaluate(IReadOnlyList<DimensionMetric> metrics, CandidateUtilityProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Id) || string.IsNullOrWhiteSpace(profile.Version) || !Enum.IsDefined(profile.Archetype)
            || !double.IsFinite(profile.Temperature) || profile.Temperature < 0)
            return Result<EvaluationAggregate>.Fail("invalid_candidate_utility_profile");
        return MetricAggregation.Evaluate(metrics, profile.Weights, profile.MinimumCoverage);
    }

    public static Result<CounterfactualEvaluation> Compare(IReadOnlyList<DimensionMetric> before,
        IReadOnlyList<DimensionMetric> after, CandidateUtilityProfile profile, decimal? opportunityCost = null, string? costUnit = null)
    {
        if (opportunityCost is <= 0 || opportunityCost.HasValue != !string.IsNullOrWhiteSpace(costUnit))
            return Result<CounterfactualEvaluation>.Fail("invalid_counterfactual_opportunity_cost");
        var left = Evaluate(before, profile);
        if (!left.IsSuccess)
            return Result<CounterfactualEvaluation>.Fail(left.Error!);
        var right = Evaluate(after, profile);
        if (!right.IsSuccess)
            return Result<CounterfactualEvaluation>.Fail(right.Error!);

        var previous = before.ToDictionary(metric => metric.Address);
        var current = after.ToDictionary(metric => metric.Address);
        var changes = previous.Keys.Concat(current.Keys).Distinct().OrderBy(address => address.Id, StringComparer.Ordinal)
            .ThenBy(address => address.Reference.Id, StringComparer.Ordinal).ThenBy(address => address.Reference.Version, StringComparer.Ordinal)
            .ThenBy(address => address.Reference.Context, StringComparer.Ordinal).ThenBy(address => address.Reference.Horizon).Select(address =>
        {
            var a = previous.GetValueOrDefault(address);
            var b = current.GetValueOrDefault(address);
            var same = a is not null && b is not null && a.Dimension == b.Dimension
                && a.Metric.Unit == b.Metric.Unit && a.Metric.Source == b.Metric.Source && a.Metric.Coverage == b.Metric.Coverage;
            return new MetricChange(address, a?.Metric.Value, b?.Metric.Value, same ? b!.Metric.Value - a!.Metric.Value : null);
        }).ToArray();

        var comparable = MetricAggregation.Comparable(left.Value!, right.Value!);
        var delta = comparable ? right.Value!.Score - left.Value!.Score : null;
        return Result<CounterfactualEvaluation>.Success(new(comparable, delta, Array.AsReadOnly(changes),
            opportunityCost is { } cost ? delta / cost : null, costUnit, comparable ? null : "evaluation_coverage_or_context_differs"));
    }

    internal static int SelectIndex(decimal[] scores, double temperature, GenerationRandom random)
    {
        var max = scores.Max();
        if (temperature == 0)
            return Array.IndexOf(scores, max);
        var options = scores.Select((score, index) => new WeightedCategory(index.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Math.Exp((double)(score - max) / temperature)));
        return int.Parse(new CategoricalDistribution(options).Sample(random), System.Globalization.CultureInfo.InvariantCulture);
    }
}

internal static class MetricAggregation
{
    internal static Result<EvaluationAggregate> Evaluate(IReadOnlyList<DimensionMetric> metrics, IReadOnlyList<MetricWeight> weights,
        decimal minimumCoverage)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(weights);
        if (minimumCoverage is < 0 or > 1 || weights.Count == 0 || weights.Any(weight => weight is null || weight.Weight <= 0
            || weight.ReferenceValue <= 0 || !Enum.IsDefined(weight.Dimension) || !Enum.IsDefined(weight.Normalization)
            || string.IsNullOrWhiteSpace(weight.BenefitGroup) || string.IsNullOrWhiteSpace(weight.Unit) || !ValidAddress(weight.Address))
            || weights.Select(weight => weight.Address).Distinct().Count() != weights.Count
            || weights.Select(weight => weight.BenefitGroup).Distinct(StringComparer.Ordinal).Count() != weights.Count
            || metrics.Any(metric => metric?.Metric is null || !ValidAddress(metric.Address) || !Enum.IsDefined(metric.Dimension)
                || !Enum.IsDefined(metric.Metric.Coverage) || string.IsNullOrWhiteSpace(metric.Metric.Unit)
                || string.IsNullOrWhiteSpace(metric.Metric.Source)
                || metric.Metric.Value is not null && metric.Metric.Coverage is (MetricCoverage.Unknown or MetricCoverage.NotApplicable)
                || metric.Metric.Value is null && metric.Metric.Coverage == MetricCoverage.Complete)
            || metrics.Select(metric => metric.Address).Distinct().Count() != metrics.Count)
            return Result<EvaluationAggregate>.Fail("invalid_metric_contract_or_duplicate_benefit");

        try
        {
            var byAddress = metrics.ToDictionary(metric => metric.Address);
            var scale = weights.Max(weight => weight.Weight);
            decimal total = 0, covered = 0, sum = 0;
            var evaluated = new List<EvaluatedMetric>();
            foreach (var weight in weights.OrderBy(weight => weight.BenefitGroup, StringComparer.Ordinal))
            {
                var current = byAddress.GetValueOrDefault(weight.Address);
                var relative = weight.Weight / scale;
                if (relative == 0)
                    return Result<EvaluationAggregate>.Fail("metric_weight_numeric_underflow");
                total += relative;
                if (current is not null && (current.Dimension != weight.Dimension || current.Metric.Unit != weight.Unit))
                    return Result<EvaluationAggregate>.Fail("metric_unit_or_dimension_mismatch");
                decimal? transformed = null;
                if (current?.Metric.Value is { } value && (current.Metric.Coverage == MetricCoverage.Complete
                    || weight.AcceptPartial && current.Metric.Coverage == MetricCoverage.Partial))
                {
                    transformed = Normalize(decimal.Max(0, value), weight.ReferenceValue, weight.Normalization);
                    covered += relative;
                    sum += relative * transformed.Value;
                }
                evaluated.Add(new(weight, current, transformed));
            }

            var coverage = covered / total;
            var score = covered > 0 && coverage >= minimumCoverage ? sum / covered : (decimal?)null;
            return Result<EvaluationAggregate>.Success(new(score, coverage, evaluated.AsReadOnly()));
        }
        catch (OverflowException)
        {
            return Result<EvaluationAggregate>.Fail("numeric_overflow");
        }
    }

    internal static bool Comparable(EvaluationAggregate a, EvaluationAggregate b) =>
        a.Score.HasValue && b.Score.HasValue && a.Metrics.SequenceEqual(b.Metrics, MetricComparer.Instance);

    private static bool ValidAddress(MetricAddress? address) => address?.Reference is { } reference
        && !string.IsNullOrWhiteSpace(address.Id) && !string.IsNullOrWhiteSpace(reference.Id)
        && !string.IsNullOrWhiteSpace(reference.Version) && !string.IsNullOrWhiteSpace(reference.Context)
        && Enum.IsDefined(reference.Horizon);

    private static decimal Normalize(decimal value, decimal reference, MetricNormalization normalization)
    {
        if (normalization == MetricNormalization.SaturatingIncrease)
            return value <= reference ? (value / reference) / (1 + value / reference) : 1 / (1 + reference / value);
        var bounded = value >= reference ? 1 : value / reference;
        return normalization == MetricNormalization.BoundedDecrease ? 1 - bounded : bounded;
    }

    private sealed class MetricComparer : IEqualityComparer<EvaluatedMetric>
    {
        internal static readonly MetricComparer Instance = new();

        public bool Equals(EvaluatedMetric? x, EvaluatedMetric? y) => x is not null && y is not null && x.Weight == y.Weight
            && x.Normalized.HasValue == y.Normalized.HasValue
            && x.Original?.Metric.Coverage == y.Original?.Metric.Coverage && x.Original?.Metric.Source == y.Original?.Metric.Source;

        public int GetHashCode(EvaluatedMetric obj) => obj.Weight.GetHashCode();
    }
}
