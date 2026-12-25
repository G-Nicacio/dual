namespace Dualidade.Rules.Generation;

public sealed record ExactQuota(string AxisId, string ChoiceId, int Count);

public sealed class ExactCompositionResult
{
    internal ExactCompositionResult(
        FiniteSearchStatus status, string? diagnostic = null, int attempts = 0,
        FiniteCombination[]? composition = null)
    {
        Status = status;
        Diagnostic = diagnostic;
        Attempts = attempts;
        Composition = Array.AsReadOnly(composition ?? []);
    }

    public FiniteSearchStatus Status { get; }
    public string? Diagnostic { get; }
    public int Attempts { get; }
    public IReadOnlyList<FiniteCombination> Composition { get; }
}

public static class ExactComposition
{
    public const int DefaultAttemptLimit = 100_000;

    private sealed record Candidate(FiniteCombination Combination, int[] QuotaIndices);

    public static ExactCompositionResult Solve(
        ConditionedDomain domain, int batchSize, IEnumerable<ExactQuota> quotas,
        int attemptLimit = DefaultAttemptLimit)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(quotas);
        if (batchSize < 1 || attemptLimit < 1)
            return new(FiniteSearchStatus.InvalidConfiguration, "Batch size and attempt limit must be positive.");
        if (domain.Status == FiniteSearchStatus.InvalidConfiguration)
            return new(FiniteSearchStatus.InvalidConfiguration, domain.Diagnostic);

        var requested = quotas.ToArray();
        if (requested.Length == 0)
            return new(FiniteSearchStatus.InvalidConfiguration, "At least one axis quota is required.");

        var canonical = requested.OrderBy(quota => quota.AxisId, StringComparer.Ordinal)
            .ThenBy(quota => quota.ChoiceId, StringComparer.Ordinal).ToArray();
        var indices = new Dictionary<(string Axis, string Choice), int>();
        for (var index = 0; index < canonical.Length; index++)
        {
            var quota = canonical[index];
            if (string.IsNullOrWhiteSpace(quota.AxisId) || string.IsNullOrWhiteSpace(quota.ChoiceId) || quota.Count < 0)
                return new(FiniteSearchStatus.InvalidConfiguration, "Quota IDs must be nonblank and counts nonnegative.");
            if (!indices.TryAdd((quota.AxisId, quota.ChoiceId), index))
                return new(FiniteSearchStatus.InvalidConfiguration, $"Duplicate quota '{quota.AxisId}/{quota.ChoiceId}'.");
        }

        var groups = canonical.GroupBy(quota => quota.AxisId, StringComparer.Ordinal).ToArray();
        foreach (var group in groups)
        {
            if (group.Sum(quota => (long)quota.Count) != batchSize)
                return new(FiniteSearchStatus.InvalidConfiguration, $"Quotas for axis '{group.Key}' must sum to {batchSize}.");
        }

        if (domain.Status is FiniteSearchStatus.ComputationalLimit or FiniteSearchStatus.Inconclusive)
            return new(FiniteSearchStatus.Inconclusive, $"Composition requires a completed joint domain. {domain.Diagnostic}");

        var available = domain.Marginals.ToDictionary(marginal => (marginal.AxisId, marginal.ChoiceId));
        foreach (var quota in canonical)
        {
            if (!available.ContainsKey((quota.AxisId, quota.ChoiceId)))
                return new(FiniteSearchStatus.InvalidConfiguration, $"Unknown quota choice '{quota.AxisId}/{quota.ChoiceId}'.");
        }

        if (domain.Status == FiniteSearchStatus.ProvenInfeasible)
            return new(FiniteSearchStatus.ProvenInfeasible, domain.Diagnostic);

        foreach (var quota in canonical)
        {
            if (quota.Count > 0 && available[(quota.AxisId, quota.ChoiceId)].Effective?.Numerator.IsZero == true)
                return new(FiniteSearchStatus.ProvenInfeasible,
                    $"Positive quota '{quota.AxisId}/{quota.ChoiceId}' has no valid combination of positive mass.");
        }

        var remaining = canonical.Select(quota => quota.Count).ToArray();
        var axes = groups.Select(group => group.Key).ToArray();
        var candidates = new List<Candidate>();
        foreach (var combination in domain.Combinations)
        {
            if (combination.Effective?.Numerator.Sign != 1)
                continue;

            var quotaIndices = new int[axes.Length];
            var eligible = true;
            for (var axis = 0; axis < axes.Length; axis++)
            {
                var id = axes[axis];
                if (!indices.TryGetValue((id, combination.Choices[id]), out var index) || remaining[index] == 0)
                {
                    eligible = false;
                    break;
                }
                quotaIndices[axis] = index;
            }

            if (eligible)
                candidates.Add(new(combination, quotaIndices));
        }

        if (candidates.Count == 0)
            return new(FiniteSearchStatus.ProvenInfeasible, "No positive-mass combination fits the required axes together.");
        if (batchSize > attemptLimit)
            return new(FiniteSearchStatus.ComputationalLimit, "Batch size exceeds the minimum work allowed by the attempt limit.");

        return Search(candidates, remaining, batchSize, attemptLimit);
    }

    private static ExactCompositionResult Search(
        List<Candidate> candidates, int[] remaining, int batchSize, int attemptLimit)
    {
        // Enumerate multisets as nondecreasing candidate indices. Order within a batch imposes no constraint.
        var chosen = new int[batchSize];
        var next = new int[batchSize];
        var depth = 0;
        var attempts = 0;
        while (true)
        {
            if (next[depth] == candidates.Count)
            {
                if (depth == 0)
                    return new(FiniteSearchStatus.ProvenInfeasible, "Exhausted all compositions compatible with the quotas.", attempts);
                depth--;
                foreach (var index in candidates[chosen[depth]].QuotaIndices)
                    remaining[index]++;
                continue;
            }

            if (attempts == attemptLimit)
                return new(FiniteSearchStatus.ComputationalLimit, "Quota search exhausted its attempt limit before a conclusion.", attempts);

            var choice = next[depth]++;
            var candidate = candidates[choice];
            attempts++;
            if (candidate.QuotaIndices.Any(index => remaining[index] == 0))
                continue;

            foreach (var index in candidate.QuotaIndices)
                remaining[index]--;
            chosen[depth] = choice;
            if (++depth == batchSize)
            {
                // Each slot consumed one count in every constrained axis, whose initial sum was batchSize.
                return new(FiniteSearchStatus.ValidDomain, attempts: attempts,
                    composition: chosen.Select(index => candidates[index].Combination).ToArray());
            }
            next[depth] = choice;
        }
    }
}
