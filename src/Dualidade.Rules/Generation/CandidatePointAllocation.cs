using System.Numerics;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

internal sealed record AllocationPreference(int Minimum, int Maximum, decimal Weight);

internal static class CandidatePointAllocation
{
    internal static Result<int[]> Allocate(int total, AllocationPreference[] preferences)
    {
        if (!Feasible(total, preferences))
            return Result<int[]>.Fail("candidate_allocation_infeasible");

        var amounts = preferences.Select(p => p.Minimum).ToArray();
        var weights = preferences.Select(p => IntegerWeight(p.Weight)).ToArray();
        var remaining = total - amounts.Sum();
        while (remaining > 0)
        {
            var active = Enumerable.Range(0, preferences.Length).Where(i => amounts[i] < preferences[i].Maximum).ToArray();
            var weightSum = active.Aggregate(BigInteger.Zero, (sum, i) => sum + weights[i]);
            var even = weightSum.IsZero;
            if (even)
                weightSum = active.Length;

            var before = remaining;
            var residues = new List<(int Index, BigInteger Fraction)>();
            var saturated = false;
            foreach (var index in active)
            {
                var share = BigInteger.DivRem(before * (even ? BigInteger.One : weights[index]), weightSum, out var fraction);
                var capacity = preferences[index].Maximum - amounts[index];
                var points = Math.Min(capacity, (int)share);
                amounts[index] += points;
                remaining -= points;
                saturated |= share >= capacity;
                residues.Add((index, fraction));
            }

            // Recompute proportions when a cap clipped a share, then assign integer remainders canonically.
            if (saturated)
                continue;
            foreach (var (index, _) in residues.OrderByDescending(item => item.Fraction).ThenBy(item => item.Index))
            {
                if (remaining == 0)
                    break;
                amounts[index]++;
                remaining--;
            }
        }

        return Result<int[]>.Success(amounts);
    }

    internal static bool Feasible(int total, AllocationPreference[] preferences) =>
        total >= 0 && preferences.All(p => p.Minimum >= 0 && p.Maximum >= p.Minimum && p.Weight >= 0)
        && preferences.Sum(p => (long)p.Minimum) <= total && preferences.Sum(p => (long)p.Maximum) >= total;

    private static BigInteger IntegerWeight(decimal weight)
    {
        var bits = decimal.GetBits(weight);
        var unscaled = new BigInteger((uint)bits[0]) + (new BigInteger((uint)bits[1]) << 32)
            + (new BigInteger((uint)bits[2]) << 64);
        return unscaled * BigInteger.Pow(10, 28 - ((bits[3] >> 16) & 0xFF));
    }
}
