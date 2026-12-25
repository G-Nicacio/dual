using System.Buffers.Binary;
using System.Numerics;

namespace Dualidade.Rules.Generation;

public sealed record FixedDistribution<T>(T Value)
{
    public T Sample() => Value;
}

public readonly record struct WeightedCategory(string Id, double Weight);

public sealed class CategoricalDistribution
{
    private const int MaxSamplingAttempts = 128;

    private readonly string[] ids;
    private readonly BigInteger[] cumulativeWeights;

    public CategoricalDistribution(IEnumerable<WeightedCategory> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);
        var ordered = categories.ToArray();
        Array.Sort(ordered, static (first, second) => StringComparer.Ordinal.Compare(first.Id, second.Id));

        var positive = new List<(string Id, ulong Significand, int Shift)>();
        string? previous = null;
        foreach (var category in ordered)
        {
            var id = GenerationSeed.ValidateIdentifier(category.Id, nameof(categories));
            if (StringComparer.Ordinal.Equals(previous, id))
                throw new ArgumentException($"Duplicate category '{id}'.", nameof(categories));
            previous = id;

            if (!double.IsFinite(category.Weight) || category.Weight < 0)
                throw new ArgumentException($"Weight for '{id}' must be finite and nonnegative.", nameof(categories));
            if (category.Weight == 0)
                continue;

            var (significand, shift) = ExactWeight(category.Weight);
            positive.Add((id, significand, shift));
        }

        if (positive.Count == 0)
            throw new ArgumentException("At least one category must have positive weight.", nameof(categories));

        // All weights are integer multiples of a common power of two.
        var commonShift = positive.Min(category => category.Shift);
        ids = new string[positive.Count];
        cumulativeWeights = new BigInteger[positive.Count];
        var total = BigInteger.Zero;
        for (var index = 0; index < positive.Count; index++)
        {
            var (id, significand, shift) = positive[index];
            total += new BigInteger(significand) << (shift - commonShift);
            ids[index] = id;
            cumulativeWeights[index] = total;
        }
    }

    public string Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (ids.Length == 1)
            return ids[0];

        var ticket = DrawBelow(random, cumulativeWeights[^1]);
        // The ticket is zero-based. The matching category has the first prefix strictly above it.
        var index = Array.BinarySearch(cumulativeWeights, ticket + BigInteger.One);
        return ids[index >= 0 ? index : ~index];
    }

    private static (ulong Significand, int Shift) ExactWeight(double weight)
    {
        var bits = BitConverter.DoubleToUInt64Bits(weight);
        var exponent = (int)(bits >> 52);
        var significand = bits & 0x000F_FFFF_FFFF_FFFFUL;
        if (exponent != 0)
            significand |= 1UL << 52;

        // The unscaled unit is 2^-1074. Remove factors of two to keep the ticket small.
        var trailingZeros = BitOperations.TrailingZeroCount(significand);
        return (significand >> trailingZeros, Math.Max(0, exponent - 1) + trailingZeros);
    }

    private static BigInteger DrawBelow(GenerationRandom random, BigInteger exclusiveUpperBound)
    {
        var bitCount = (int)(exclusiveUpperBound - BigInteger.One).GetBitLength();
        var byteCount = (bitCount + 7) / 8;
        var wordCount = (byteCount + sizeof(ulong) - 1) / sizeof(ulong);
        // Finite binary64 weights and an int-sized category collection cap this at 272 bytes.
        Span<byte> buffer = stackalloc byte[wordCount * sizeof(ulong)];
        var topMask = (byte)(0xFF >> (byteCount * 8 - bitCount));

        for (var attempt = 0; attempt < MaxSamplingAttempts; attempt++)
        {
            for (var offset = 0; offset < buffer.Length; offset += sizeof(ulong))
                BinaryPrimitives.WriteUInt64LittleEndian(buffer[offset..], random.NextUInt64());

            buffer[byteCount - 1] &= topMask;
            var ticket = new BigInteger(buffer[..byteCount], isUnsigned: true, isBigEndian: false);
            if (ticket < exclusiveUpperBound)
                return ticket;
        }

        throw new InvalidOperationException("Categorical sampling exceeded its rejection limit.");
    }
}
