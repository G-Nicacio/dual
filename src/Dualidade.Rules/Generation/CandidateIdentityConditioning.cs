using System.Collections.ObjectModel;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record CandidateIdentityDomain(ConditionedDomain Distribution,
    IReadOnlyDictionary<FiniteCombination, Result<ResolvedCandidateIdentity>> Resolutions);

public static class CandidateIdentityConditioning
{
    // Maps categorical choices to an ordinary identity request and its server-verified facts.
    // Both callbacks must be pure and use already validated context, with no writes or acquisitions.
    public static CandidateIdentityDomain Build(IEnumerable<FiniteChoiceAxis> axes,
        Func<IReadOnlyDictionary<string, string>, CandidateIdentityRequest> requestFor,
        Func<CandidateIdentityRequest, VerifiedCandidateIdentity?>? evidenceFor = null,
        IReadOnlyDictionary<string, string>? locks = null,
        int combinationLimit = FiniteConditioning.DefaultCombinationLimit)
    {
        ArgumentNullException.ThrowIfNull(axes);
        ArgumentNullException.ThrowIfNull(requestFor);
        var requestedAxes = axes.ToArray();
        var results = new Dictionary<IReadOnlyDictionary<string, string>, Result<ResolvedCandidateIdentity>>(
            ReferenceEqualityComparer.Instance);
        var restrictions = new List<FiniteRestriction>
        {
            new("candidate-identity", choices =>
            {
                var request = requestFor(choices);
                var resolution = CandidateIdentityRules.Resolve(request, IdentitySelection.Ordinary, evidenceFor?.Invoke(request));
                results.Add(choices, resolution);
                return resolution.IsSuccess;
            })
        };

        if (locks is not null)
        {
            foreach (var (axis, choice) in locks.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!requestedAxes.Any(entry => entry.Id == axis && entry.Choices?.Any(value => value.Id == choice) == true))
                    return new(new(FiniteSearchStatus.InvalidConfiguration, $"Unknown locked choice '{axis}/{choice}'."),
                        Freeze(new Dictionary<FiniteCombination, Result<ResolvedCandidateIdentity>>()));
                restrictions.Add(new($"lock/{axis}", choices => choices[axis] == choice));
            }
        }

        var domain = FiniteConditioning.Build(requestedAxes, restrictions, combinationLimit);
        var resolutions = domain.Combinations.ToDictionary(row => row, row => results[row.Choices]);
        return new(domain, Freeze(resolutions));
    }

    private static IReadOnlyDictionary<FiniteCombination, Result<ResolvedCandidateIdentity>> Freeze(
        Dictionary<FiniteCombination, Result<ResolvedCandidateIdentity>> resolutions) =>
        new ReadOnlyDictionary<FiniteCombination, Result<ResolvedCandidateIdentity>>(resolutions);
}
