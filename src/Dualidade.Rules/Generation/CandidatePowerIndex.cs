using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum PowerIndexContext { Conventional, Resurgence }

public sealed record PowerIndexSubject(Guid CampaignId, long CampaignRevision, string CandidateId);
public sealed record PowerIndexProfile(string Id, string Version, string ReferenceSetVersion, PowerIndexContext Context,
    IReadOnlyList<MetricWeight> Metrics, decimal MinimumCoverage, decimal DisplayScale);

public sealed record PowerIndexAssessment(PowerIndexSubject Subject, string ProfileId, string ProfileVersion,
    string ReferenceSetVersion, PowerIndexContext Context, string ProfileFingerprint, decimal? Score, decimal Coverage,
    IReadOnlyList<EvaluatedMetric> Dimensions, IReadOnlyList<string> Diagnostics)
{
    public bool Experimental => true;
    public bool CompleteCoverage => Coverage == 1 && Dimensions.All(dimension =>
        dimension.Normalized.HasValue && dimension.Original?.Metric.Coverage == MetricCoverage.Complete);
}

public sealed record PowerIndexComparison(bool Comparable, decimal? Difference, string? Diagnostic);

// Authority is resolved outside this pure layer. A grant covers the aggregate only for this viewer, subject and profile.
public sealed record VerifiedPowerIndexDisclosure(Guid ViewerId, PowerIndexSubject Subject, string ProfileFingerprint);
public sealed record PowerIndexPublicSummary(string ProfileId, string ProfileVersion, decimal Score, decimal Coverage, bool Experimental);

public static class CandidatePowerIndex
{
    public const string MechanismVersion = "g09-07-experimental-1";

    public static Result<PowerIndexAssessment> Evaluate(PowerIndexSubject subject, PowerIndexProfile profile,
        IReadOnlyList<DimensionMetric> metrics)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(profile);
        if (subject.CampaignId == Guid.Empty || subject.CampaignRevision < 0 || string.IsNullOrWhiteSpace(subject.CandidateId)
            || string.IsNullOrWhiteSpace(profile.Id) || string.IsNullOrWhiteSpace(profile.Version)
            || string.IsNullOrWhiteSpace(profile.ReferenceSetVersion) || !Enum.IsDefined(profile.Context)
            || profile.DisplayScale <= 0)
            return Result<PowerIndexAssessment>.Fail("invalid_experimental_power_index_profile");

        var result = MetricAggregation.Evaluate(metrics, profile.Metrics, profile.MinimumCoverage);
        if (!result.IsSuccess)
            return Result<PowerIndexAssessment>.Fail(result.Error!);

        var evaluated = result.Value!;
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            MechanismVersion,
            profile.Id,
            profile.Version,
            profile.ReferenceSetVersion,
            profile.Context,
            profile.MinimumCoverage,
            profile.DisplayScale,
            Metrics = profile.Metrics.OrderBy(metric => metric.BenefitGroup, StringComparer.Ordinal).ToArray()
        })));
        var diagnostics = evaluated.Metrics.Where(metric => metric.Original?.Metric.Coverage != MetricCoverage.Complete)
            .Select(item => $"{item.Weight.Dimension}/{item.Weight.Address.Id}:{item.Original?.Metric.Coverage.ToString() ?? "Missing"}")
            .ToList();
        if (!evaluated.Score.HasValue)
            diagnostics.Add("power_index_coverage_insufficient");
        return Result<PowerIndexAssessment>.Success(new(subject, profile.Id, profile.Version, profile.ReferenceSetVersion,
            profile.Context, fingerprint, evaluated.Score * profile.DisplayScale, evaluated.Coverage,
            evaluated.Metrics, diagnostics.AsReadOnly()));
    }

    public static PowerIndexComparison Compare(PowerIndexAssessment left, PowerIndexAssessment right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (left.Context != right.Context || left.ProfileFingerprint != right.ProfileFingerprint)
            return new(false, null, "power_index_profile_or_context_differs");
        if (left.Subject.CampaignId != right.Subject.CampaignId
            || left.Subject.CampaignRevision != right.Subject.CampaignRevision)
            return new(false, null, "power_index_campaign_snapshot_differs");
        if (!left.CompleteCoverage || !right.CompleteCoverage
            || !MetricAggregation.Comparable(new(left.Score, left.Coverage, left.Dimensions), new(right.Score, right.Coverage, right.Dimensions)))
            return new(false, null, "power_index_coverage_or_reference_differs");
        return new(true, right.Score - left.Score, null);
    }

    public static Result<PowerIndexPublicSummary> DiscloseAggregate(PowerIndexAssessment assessment, Guid viewer,
        VerifiedPowerIndexDisclosure? grant)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        if (grant is null || viewer == Guid.Empty || grant.ViewerId != viewer || grant.Subject != assessment.Subject
            || grant.ProfileFingerprint != assessment.ProfileFingerprint)
            return Result<PowerIndexPublicSummary>.Fail("power_index_disclosure_not_authorized");
        return assessment.CompleteCoverage && assessment.Score is { } score
            ? Result<PowerIndexPublicSummary>.Success(new(assessment.ProfileId, assessment.ProfileVersion, score,
                assessment.Coverage, Experimental: true))
            : Result<PowerIndexPublicSummary>.Fail("power_index_disclosure_coverage_insufficient");
    }
}
