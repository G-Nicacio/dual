using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Frames come only from a trusted, pinned kit evaluator, never a browser or a persisted score.
public sealed record ResurgencePeakMetricFrame(ResurgencePeakScope Scope, string OriginalFingerprint,
    string AllocationFingerprint, PowerIndexContext Context, string EvaluatorVersion, IReadOnlyList<DimensionMetric> Metrics)
{
    public static ResurgencePeakMetricFrame Bind(ResurgencePeakPreview preview, string evaluatorVersion,
        IReadOnlyList<DimensionMetric> metrics) => new(preview.Scope, preview.OriginalFingerprint,
        ResurgencePeakEvaluation.AllocationFingerprint(preview), PowerIndexContext.Resurgence, evaluatorVersion, metrics);
}

public enum ResurgencePeakSearchOutcome { LocalSearchComplete, OperationLimit, ComparisonInconclusive }

public sealed record ResurgencePeakSearchResult(ResurgencePeakPreview Best, ResurgencePeakSearchOutcome Outcome,
    decimal InitialUtility, decimal BestUtility, int Operations, string UtilityProfileId, string UtilityProfileVersion,
    string EvaluatorVersion, IReadOnlyList<string> Diagnostics)
{
    public bool GlobalOptimumProven => false;
}

public sealed record ResurgencePeakIndexAssessment(ResurgencePeakScope Scope, string OriginalFingerprint,
    string AllocationFingerprint, string EvaluatorVersion, PowerIndexAssessment Assessment);

public static class ResurgencePeakEvaluation
{
    public const string Version = "g09-12a2-peak-evaluation-1";
    public const int MaximumOperations = 10_000;

    // Stable allocation identity is distinct from the original snapshot identity. Neither is an authorization token.
    public static string AllocationFingerprint(ResurgencePeakPreview preview) => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(preview.Attributes.OrderBy(a => a.Allocation.Kind).Select(a => a.Allocation).ToArray())));

    // Bounded deterministic best-improvement search over attribute transfers only. Coarse steps followed by
    // single-point transfers avoid a search linear in the potentially enormous attribute budget.
    public static Result<ResurgencePeakSearchResult> Optimize(SheetState original, ResurgencePeakScope scope,
        bool? alreadyUsedInCampaign, IReadOnlyDictionary<AttributeKind, decimal> weights, CandidateUtilityProfile profile,
        string evaluatorVersion, Func<ResurgencePeakPreview, Result<ResurgencePeakMetricFrame>> evaluate,
        int operationLimit, MasteryDefinition[]? definitions = null)
    {
        if (operationLimit is < 0 or > MaximumOperations || string.IsNullOrWhiteSpace(evaluatorVersion)
            || profile is null || evaluate is null || profile.Temperature != 0)
            return Result<ResurgencePeakSearchResult>.Fail("invalid_resurgence_peak_search_policy");
        var initial = ResurgencePeakGeneration.Build(original, scope, alreadyUsedInCampaign, weights, definitions: definitions);
        if (!initial.IsSuccess)
            return Result<ResurgencePeakSearchResult>.Fail(initial.Error!);
        var best = initial.Value!;
        // All alternatives are rebuilt from the same independent snapshot, not from mutable caller arrays.
        var snapshot = JsonSerializer.Deserialize<SheetState>(best.OriginalSheetJson)!;
        var pinnedWeights = best.Attributes.ToDictionary(a => a.Allocation.Kind, a => a.Weight);
        var baseline = Utility(best, profile, evaluatorVersion, evaluate);
        if (!baseline.IsSuccess)
            return Result<ResurgencePeakSearchResult>.Fail(baseline.Error!);
        var initialEvaluation = baseline.Value!;
        var bestEvaluation = initialEvaluation;
        var initialScore = initialEvaluation.Score!.Value;
        var diagnostics = new SortedSet<string>(StringComparer.Ordinal);
        var operations = 0;
        var total = best.Attributes.Sum(a => a.Allocation.InvestedPoints);
        var step = total == 0 ? 0 : 1;
        while (step > 0 && step <= total / 2)
            step *= 2;
        var kinds = Enum.GetValues<AttributeKind>();
        while (step > 0)
        {
            var pivot = best.Attributes.ToDictionary(a => a.Allocation.Kind, a => a.Allocation.InvestedPoints);
            var improved = false;
            foreach (var from in kinds)
            {
                if (pivot[from] < step)
                    continue;
                foreach (var to in kinds)
                {
                    if (from == to)
                        continue;
                    if (operations == operationLimit)
                        return Finish(ResurgencePeakSearchOutcome.OperationLimit);
                    operations++;
                    var proposal = new Dictionary<AttributeKind, int>(pivot);
                    proposal[from] -= step;
                    proposal[to] += step;
                    var built = ResurgencePeakGeneration.Build(snapshot, scope, false, pinnedWeights, proposal, definitions);
                    if (!built.IsSuccess)
                    {
                        diagnostics.Add(built.Error ?? "resurgence_peak_alternative_invalid");
                        continue;
                    }
                    var candidate = built.Value!;
                    var assessed = Utility(candidate, profile, evaluatorVersion, evaluate);
                    if (!assessed.IsSuccess || !MetricAggregation.Comparable(initialEvaluation, assessed.Value!))
                    {
                        diagnostics.Add(assessed.Error ?? "resurgence_peak_comparison_inconclusive");
                        continue;
                    }
                    if (assessed.Value!.Score!.Value <= bestEvaluation.Score!.Value)
                        continue;
                    best = candidate;
                    bestEvaluation = assessed.Value!;
                    improved = true;
                }
            }
            if (!improved)
                step /= 2;
        }
        return Finish(diagnostics.Count == 0 ? ResurgencePeakSearchOutcome.LocalSearchComplete : ResurgencePeakSearchOutcome.ComparisonInconclusive);

        Result<ResurgencePeakSearchResult> Finish(ResurgencePeakSearchOutcome outcome) =>
            Result<ResurgencePeakSearchResult>.Success(new(best, outcome, initialScore, bestEvaluation.Score!.Value,
                operations, profile.Id, profile.Version, evaluatorVersion, Array.AsReadOnly(diagnostics.ToArray())));
    }

    // IP is an independent assessment; it is not the optimizer's utility score and never uses a conventional profile.
    public static Result<ResurgencePeakIndexAssessment> EvaluateIndex(ResurgencePeakPreview preview, PowerIndexProfile profile,
        string evaluatorVersion, Func<ResurgencePeakPreview, Result<ResurgencePeakMetricFrame>> evaluate)
    {
        if (profile.Context != PowerIndexContext.Resurgence)
            return Result<ResurgencePeakIndexAssessment>.Fail("resurgence_power_index_context_required");
        var frame = ReadFrame(preview, evaluatorVersion, evaluate);
        if (!frame.IsSuccess)
            return Result<ResurgencePeakIndexAssessment>.Fail(frame.Error!);
        var assessed = CandidatePowerIndex.Evaluate(new(preview.Scope.CampaignId, preview.Scope.CampaignRevision,
            preview.Scope.CharacterId.ToString("D")), profile, frame.Value!.Metrics);
        return assessed.IsSuccess
            ? Result<ResurgencePeakIndexAssessment>.Success(new(preview.Scope, preview.OriginalFingerprint,
                frame.Value!.AllocationFingerprint, evaluatorVersion, assessed.Value!))
            : Result<ResurgencePeakIndexAssessment>.Fail(assessed.Error!);
    }

    private static Result<EvaluationAggregate> Utility(ResurgencePeakPreview preview, CandidateUtilityProfile profile,
        string evaluatorVersion, Func<ResurgencePeakPreview, Result<ResurgencePeakMetricFrame>> evaluate)
    {
        var frame = ReadFrame(preview, evaluatorVersion, evaluate);
        if (!frame.IsSuccess)
            return Result<EvaluationAggregate>.Fail(frame.Error!);
        var assessed = CandidateUtility.Evaluate(frame.Value!.Metrics, profile);
        if (!assessed.IsSuccess)
            return assessed;
        var value = assessed.Value!;
        return value.Score.HasValue && value.Coverage == 1 && value.Metrics.All(m => m.Normalized.HasValue
            && m.Original?.Metric.Coverage == MetricCoverage.Complete)
            ? assessed : Result<EvaluationAggregate>.Fail("resurgence_peak_utility_incomplete");
    }

    private static Result<ResurgencePeakMetricFrame> ReadFrame(ResurgencePeakPreview preview, string evaluatorVersion,
        Func<ResurgencePeakPreview, Result<ResurgencePeakMetricFrame>> evaluate)
    {
        if (preview.Version != ResurgencePeakGeneration.Version || string.IsNullOrWhiteSpace(evaluatorVersion) || evaluate is null)
            return Result<ResurgencePeakMetricFrame>.Fail("invalid_resurgence_peak_evaluation_policy");
        var result = evaluate(preview);
        if (!result.IsSuccess)
            return result;
        var frame = result.Value;
        return frame is not null && frame.Scope == preview.Scope && frame.OriginalFingerprint == preview.OriginalFingerprint
            && frame.AllocationFingerprint == AllocationFingerprint(preview) && frame.Context == PowerIndexContext.Resurgence
            && frame.EvaluatorVersion == evaluatorVersion && frame.Metrics is not null
            ? result : Result<ResurgencePeakMetricFrame>.Fail("resurgence_peak_metric_frame_mismatch");
    }
}
