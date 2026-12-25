using System.Numerics;

namespace Dualidade.Rules.Generation;

// Condition free axes on each constrained tuple of a feasible witness. The choice of the witness
// itself remains canonical: this is not a sample from all feasible joint quota compositions.
internal sealed class ExactFreeAxisSampler
{
    private readonly string[] axes;
    private readonly Dictionary<string, ConditionedDomain> groups;

    internal ExactFreeAxisSampler(ConditionedDomain domain, IReadOnlyList<ExactQuota> quotas)
    {
        axes = quotas.Select(quota => quota.AxisId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        groups = domain.Combinations.Where(row => row.Effective?.Numerator.Sign == 1).GroupBy(Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => CreateSampler(group.ToArray()), StringComparer.Ordinal);
    }

    internal FiniteCombination Sample(FiniteCombination witness, GenerationRandom random) => groups[Key(witness)].Sample(random);

    private string Key(FiniteCombination row) => string.Concat(axes.Select(axis =>
        FormattableString.Invariant($"{row.Choices[axis].Length}:{row.Choices[axis]}")));

    private static ConditionedDomain CreateSampler(FiniteCombination[] rows)
    {
        // Exact effective probabilities are rational numbers. Use a common denominator without rounding to double.
        var denominator = BigInteger.One;
        foreach (var row in rows)
        {
            var next = row.Effective!.Denominator;
            denominator = denominator / BigInteger.GreatestCommonDivisor(denominator, next) * next;
        }
        var cumulative = new BigInteger[rows.Length];
        var total = BigInteger.Zero;
        for (var index = 0; index < rows.Length; index++)
        {
            var probability = rows[index].Effective!;
            total += probability.Numerator * (denominator / probability.Denominator);
            cumulative[index] = total;
        }
        return new(FiniteSearchStatus.ValidDomain, cumulative: cumulative, selectable: rows);
    }
}
