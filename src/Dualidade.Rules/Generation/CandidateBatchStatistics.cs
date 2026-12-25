namespace Dualidade.Rules.Generation;

public sealed record BatchFrequency(string RecipeId, string AxisId, string ChoiceId, int Planned, int Ready);
public sealed record BatchMetricObservation(string CandidateId, MechanicalMetric? Metric);
public sealed record BatchMetricSummary(int Total, int Measured, int UnknownOrPartial, double? Mean, double? Median,
    double? PopulationDeviation, double? Minimum, double? Maximum, double? P05, double? P95, string? Diagnostic);
public sealed record BatchCorrelation(int Total, int Paired, double? Pearson, string? Diagnostic);
public sealed record BatchSelection(IReadOnlyList<string> Selected, IReadOnlyList<string> Remaining,
    IReadOnlyList<string> Unranked, string? Diagnostic);

public static class CandidateBatchStatistics
{
    public static IReadOnlyList<BatchFrequency> Frequencies<T>(CandidateBatchResult<T> batch) where T : class
    {
        ArgumentNullException.ThrowIfNull(batch);
        var counts = batch.Rows.Where(row => row.Slot.Choice is not null)
            .SelectMany(row => row.Slot.Choice!.Choices.Select(choice =>
                (row.Slot.RecipeId, AxisId: choice.Key, ChoiceId: choice.Value, row.Attempt.Status)))
            .GroupBy(row => (row.RecipeId, row.AxisId, row.ChoiceId))
            .ToDictionary(group => group.Key, group => (Planned: group.Count(), Ready: group.Count(row => row.Status == BatchSlotStatus.Ready)));
        var keys = counts.Keys.Concat(batch.Compositions.SelectMany(plan => plan.Marginals.Select(marginal =>
            (plan.RecipeId, marginal.AxisId, marginal.ChoiceId)))).Distinct();
        return Array.AsReadOnly(keys.OrderBy(key => key.RecipeId, StringComparer.Ordinal).ThenBy(key => key.AxisId, StringComparer.Ordinal)
            .ThenBy(key => key.ChoiceId, StringComparer.Ordinal).Select(key =>
            {
                var count = counts.GetValueOrDefault(key);
                return new BatchFrequency(key.RecipeId, key.AxisId, key.ChoiceId, count.Planned, count.Ready);
            }).ToArray());
    }

    // One metric, same reference, unit and source, complete observations only. A missing value is not zero.
    // Percentiles are linearly interpolated on index p*(n-1); deviation is population (not sample) deviation.
    public static BatchMetricSummary Summarize(IReadOnlyList<BatchMetricObservation> observations)
    {
        Validate(observations);
        var measured = Complete(observations);
        if (!SameMetric(measured))
            return Empty(observations.Count, "batch_metric_context_differs");
        if (measured.Length == 0)
            return Empty(observations.Count, "batch_metric_unavailable");
        var values = measured.Select(row => (double)row.Metric!.Value!.Value).Order().ToArray();
        var mean = values.Average();
        var deviation = Math.Sqrt(values.Select(value => (value - mean) * (value - mean)).Average());
        return new(observations.Count, values.Length, observations.Count - values.Length, mean, Percentile(values, .5),
            deviation, values[0], values[^1], Percentile(values, .05), Percentile(values, .95), null);
    }

    public static BatchCorrelation Correlate(IReadOnlyList<BatchMetricObservation> first, IReadOnlyList<BatchMetricObservation> second)
    {
        Validate(first);
        Validate(second);
        var a = Complete(first);
        var b = Complete(second);
        var total = first.Select(row => row.CandidateId).Union(second.Select(row => row.CandidateId), StringComparer.Ordinal).Count();
        if (!SameMetric(a) || !SameMetric(b))
            return new(total, 0, null, "batch_metric_context_differs");
        var lookup = b.ToDictionary(row => row.CandidateId, StringComparer.Ordinal);
        var pairs = a.Where(row => lookup.ContainsKey(row.CandidateId)).OrderBy(row => row.CandidateId, StringComparer.Ordinal)
            .Select(row => (X: (double)row.Metric!.Value!.Value, Y: (double)lookup[row.CandidateId].Metric!.Value!.Value)).ToArray();
        if (pairs.Length < 2)
            return new(total, pairs.Length, null, "batch_correlation_insufficient_pairs");
        var xMean = pairs.Average(pair => pair.X);
        var yMean = pairs.Average(pair => pair.Y);
        var xx = pairs.Sum(pair => (pair.X - xMean) * (pair.X - xMean));
        var yy = pairs.Sum(pair => (pair.Y - yMean) * (pair.Y - yMean));
        if (xx == 0 || yy == 0)
            return new(total, pairs.Length, null, "batch_correlation_constant_metric");
        var xy = pairs.Sum(pair => (pair.X - xMean) * (pair.Y - yMean));
        return new(total, pairs.Length, Math.Clamp(xy / Math.Sqrt(xx * yy), -1, 1), null);
    }

    public static BatchSelection TopMetric(IReadOnlyList<BatchMetricObservation> observations, int count, bool descending = true)
    {
        Validate(observations);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var measured = Complete(observations);
        var all = observations.Select(row => row.CandidateId).ToArray();
        if (!SameMetric(measured))
            return Select(all, [], all, "batch_metric_context_differs");
        var ordered = descending ? measured.OrderByDescending(row => row.Metric!.Value!.Value) : measured.OrderBy(row => row.Metric!.Value!.Value);
        var ranked = ordered.ThenBy(row => row.CandidateId, StringComparer.Ordinal).Select(row => row.CandidateId).ToArray();
        var unranked = all.Except(ranked, StringComparer.Ordinal).ToArray();
        return Select(all, ranked.Take(count), unranked, unranked.Length == 0 ? null : "batch_ranking_partial_population");
    }

    // All scores are evaluated using one profile; partial coverage never participates in the global order.
    public static BatchSelection TopUtility(IReadOnlyDictionary<string, IReadOnlyList<DimensionMetric>> observations,
        CandidateUtilityProfile profile, int count)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var all = observations.Keys.ToArray();
        var measured = new List<(string Id, EvaluationAggregate Score)>();
        foreach (var (id, metrics) in observations)
        {
            var result = CandidateUtility.Evaluate(metrics, profile);
            if (!result.IsSuccess)
                return Select(all, [], all, result.Error);
            var score = result.Value!;
            if (score.Score.HasValue && score.Coverage == 1 && score.Metrics.All(metric => metric.Normalized.HasValue
                && metric.Original?.Metric.Coverage == MetricCoverage.Complete))
                measured.Add((id, score));
        }
        if (measured.Count > 0 && measured.Any(row => !MetricAggregation.Comparable(measured[0].Score, row.Score)))
            return Select(all, [], all, "batch_utility_context_differs");
        var ranked = measured.OrderByDescending(row => row.Score.Score).ThenBy(row => row.Id, StringComparer.Ordinal)
            .Select(row => row.Id).ToArray();
        var unranked = all.Except(ranked, StringComparer.Ordinal).ToArray();
        return Select(all, ranked.Take(count), unranked, unranked.Length == 0 ? null : "batch_ranking_partial_population");
    }

    // IP comparison is stricter than sorting raw provisional scores: all ranked entries must be complete and comparable.
    // Incompatible complete contexts invalidate the ranking instead of silently picking a favored cohort.
    public static BatchSelection TopPowerIndex(IReadOnlyDictionary<string, PowerIndexAssessment?> observations, int count)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var all = observations.Keys.ToArray();
        var measured = observations.Where(pair => pair.Value is { CompleteCoverage: true, Score: not null }).ToArray();
        if (measured.Any(pair => pair.Key != pair.Value!.Subject.CandidateId))
            return Select(all, [], all, "batch_power_index_subject_mismatch");
        if (measured.Length > 0 && measured.Any(pair => !CandidatePowerIndex.Compare(measured[0].Value!, pair.Value!).Comparable))
            return Select(all, [], all, "batch_power_index_context_differs");
        var ranked = measured.OrderByDescending(pair => pair.Value!.Score).ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key).ToArray();
        var unranked = all.Except(ranked, StringComparer.Ordinal).ToArray();
        return Select(all, ranked.Take(count), unranked, unranked.Length == 0 ? null : "batch_ranking_partial_population");
    }

    // Pure selection: no mutation, approval, discard, persistence or export of private data.
    private static BatchSelection Select(IEnumerable<string> all, IEnumerable<string> selected, IEnumerable<string> unranked, string? diagnostic)
    {
        var chosen = selected.ToArray();
        return new(Array.AsReadOnly(chosen), Array.AsReadOnly(all.Except(chosen, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()),
            Array.AsReadOnly(unranked.Order(StringComparer.Ordinal).ToArray()), diagnostic);
    }

    private static void Validate(IReadOnlyList<BatchMetricObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        if (observations.Any(row => row is null || string.IsNullOrWhiteSpace(row.CandidateId))
            || observations.Select(row => row.CandidateId).Distinct(StringComparer.Ordinal).Count() != observations.Count)
            throw new ArgumentException("Each observation must have a unique candidate ID.", nameof(observations));
    }

    private static BatchMetricObservation[] Complete(IEnumerable<BatchMetricObservation> rows) =>
        rows.Where(row => row.Metric is { Coverage: MetricCoverage.Complete, Value: not null }).ToArray();

    private static bool SameMetric(BatchMetricObservation[] rows) => rows.Length == 0 || rows.All(row =>
        row.Metric!.Id == rows[0].Metric!.Id && row.Metric!.Unit == rows[0].Metric!.Unit
        && row.Metric!.Reference == rows[0].Metric!.Reference && row.Metric!.Source == rows[0].Metric!.Source);

    private static BatchMetricSummary Empty(int count, string diagnostic) =>
        new(count, 0, count, null, null, null, null, null, null, null, diagnostic);

    private static double Percentile(double[] sorted, double p)
    {
        var position = p * (sorted.Length - 1);
        var lower = (int)Math.Floor(position);
        var upper = (int)Math.Ceiling(position);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }
}
