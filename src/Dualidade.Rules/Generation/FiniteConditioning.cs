using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Numerics;

namespace Dualidade.Rules.Generation;

public enum FiniteSearchStatus
{
    InvalidConfiguration,
    ValidDomain,
    ProvenInfeasible,
    ComputationalLimit,
    Inconclusive
}

public sealed record ExactProbability
{
    internal ExactProbability(BigInteger numerator, BigInteger denominator)
    {
        var divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
        Numerator = numerator / divisor;
        Denominator = denominator / divisor;
    }

    public BigInteger Numerator { get; }
    public BigInteger Denominator { get; }
}

public sealed record FiniteChoiceAxis(string Id, IReadOnlyList<WeightedCategory> Choices);

// The predicate must be pure. Its ID describes the reason when the combination is rejected.
public sealed record FiniteRestriction(string Id, Func<IReadOnlyDictionary<string, string>, bool> Allows);

public sealed record FiniteCombination(
    IReadOnlyDictionary<string, string> Choices,
    ExactProbability Requested,
    ExactProbability? Effective,
    IReadOnlyList<string> Exclusions);

public sealed record FiniteMarginal(string AxisId, string ChoiceId, ExactProbability Requested, ExactProbability? Effective);

public sealed class ConditionedDomain
{
    private const int MaxSamplingAttempts = 128;

    private readonly BigInteger[] cumulative;
    private readonly FiniteCombination[] selectable;

    internal ConditionedDomain(
        FiniteSearchStatus status, string? diagnostic = null, ExactProbability? validMass = null,
        FiniteCombination[]? combinations = null, FiniteMarginal[]? marginals = null,
        BigInteger[]? cumulative = null, FiniteCombination[]? selectable = null)
    {
        Status = status;
        Diagnostic = diagnostic;
        ValidMass = validMass;
        Combinations = Array.AsReadOnly(combinations ?? []);
        Marginals = Array.AsReadOnly(marginals ?? []);
        this.cumulative = cumulative ?? [];
        this.selectable = selectable ?? [];
    }

    public FiniteSearchStatus Status { get; }
    public string? Diagnostic { get; }
    public ExactProbability? ValidMass { get; }
    public IReadOnlyList<FiniteCombination> Combinations { get; }
    public IReadOnlyList<FiniteMarginal> Marginals { get; }

    public FiniteCombination Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (Status != FiniteSearchStatus.ValidDomain)
            throw new InvalidOperationException("Sampling requires a complete domain with positive valid mass.");
        if (selectable.Length == 1)
            return selectable[0];

        var total = cumulative[^1];
        var bitCount = checked((int)(total - BigInteger.One).GetBitLength());
        var byteCount = (bitCount + 7) / 8;
        var wordCount = (byteCount + sizeof(ulong) - 1) / sizeof(ulong);
        var buffer = new byte[wordCount * sizeof(ulong)];
        var topMask = (byte)(0xFF >> (byteCount * 8 - bitCount));
        for (var attempt = 0; attempt < MaxSamplingAttempts; attempt++)
        {
            for (var offset = 0; offset < buffer.Length; offset += sizeof(ulong))
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(offset), random.NextUInt64());

            buffer[byteCount - 1] &= topMask;
            var ticket = new BigInteger(buffer.AsSpan(0, byteCount), isUnsigned: true, isBigEndian: false);
            if (ticket < total)
            {
                var index = Array.BinarySearch(cumulative, ticket + BigInteger.One);
                return selectable[index >= 0 ? index : ~index];
            }
        }

        throw new InvalidOperationException("Joint sampling exceeded its rejection limit.");
    }
}

public static class FiniteConditioning
{
    public const int DefaultCombinationLimit = 4096;

    private sealed record Axis(string Id, string[] Choices, BigInteger[] Masses, BigInteger Total);
    private sealed record Row(IReadOnlyDictionary<string, string> Choices, BigInteger Mass, string[] Exclusions);

    public static ConditionedDomain Build(
        IEnumerable<FiniteChoiceAxis> axes, IEnumerable<FiniteRestriction> restrictions,
        int combinationLimit = DefaultCombinationLimit)
    {
        ArgumentNullException.ThrowIfNull(axes);
        ArgumentNullException.ThrowIfNull(restrictions);
        if (combinationLimit < 1)
            return new(FiniteSearchStatus.InvalidConfiguration, "Combination limit must be positive.");

        Axis[] orderedAxes;
        FiniteRestriction[] orderedRestrictions;
        try
        {
            orderedAxes = axes.OrderBy(axis => axis.Id, StringComparer.Ordinal).Select(PrepareAxis).ToArray();
            orderedRestrictions = restrictions.OrderBy(rule => rule.Id, StringComparer.Ordinal).ToArray();
            if (orderedAxes.Length == 0)
                throw new ArgumentException("At least one axis is required.");
            RequireUniqueIds(orderedAxes.Select(axis => axis.Id));
            RequireUniqueIds(orderedRestrictions.Select(rule => rule.Id));
            foreach (var restriction in orderedRestrictions)
                ArgumentNullException.ThrowIfNull(restriction.Allows);
        }
        catch (ArgumentException error)
        {
            return new(FiniteSearchStatus.InvalidConfiguration, error.Message);
        }

        var combinationCount = 1;
        var requestedTotal = BigInteger.One;
        foreach (var axis in orderedAxes)
        {
            if (axis.Choices.Length > combinationLimit / combinationCount)
                return new(FiniteSearchStatus.ComputationalLimit, $"Enumeration exceeds {combinationLimit} combinations.");
            combinationCount *= axis.Choices.Length;
            requestedTotal *= axis.Total;
        }

        return Enumerate(orderedAxes, orderedRestrictions, combinationCount, requestedTotal);
    }

    private static Axis PrepareAxis(FiniteChoiceAxis axis)
    {
        var id = GenerationSeed.ValidateIdentifier(axis.Id, nameof(axis.Id));
        ArgumentNullException.ThrowIfNull(axis.Choices);
        var entries = axis.Choices.OrderBy(choice => choice.Id, StringComparer.Ordinal).ToArray();
        RequireUniqueIds(entries.Select(choice => choice.Id));

        var commonShift = int.MaxValue;
        var scaled = new (ulong Significand, int Shift)[entries.Length];
        for (var index = 0; index < entries.Length; index++)
        {
            var weight = entries[index].Weight;
            if (weight < 0 || !double.IsFinite(weight))
                throw new ArgumentException($"Axis '{id}' has a nonfinite or negative weight for '{entries[index].Id}'.");
            if (weight == 0)
                continue;

            // A binary64 is an integer multiple of 2^-1074; remove factors of two before finding the axis unit.
            var bits = BitConverter.DoubleToUInt64Bits(weight);
            var exponent = (int)(bits >> 52);
            var significand = bits & 0x000F_FFFF_FFFF_FFFFUL;
            if (exponent != 0)
                significand |= 1UL << 52;
            var trailingZeros = BitOperations.TrailingZeroCount(significand);
            var shift = Math.Max(0, exponent - 1) + trailingZeros;
            scaled[index] = (significand >> trailingZeros, shift);
            commonShift = Math.Min(commonShift, shift);
        }

        if (commonShift == int.MaxValue)
            throw new ArgumentException($"Axis '{id}' requires at least one positive weight.");

        var masses = new BigInteger[entries.Length];
        var total = BigInteger.Zero;
        for (var index = 0; index < masses.Length; index++)
        {
            var (significand, shift) = scaled[index];
            if (significand == 0)
                continue;
            masses[index] = new BigInteger(significand) << (shift - commonShift);
            total += masses[index];
        }

        return new(id, entries.Select(choice => choice.Id).ToArray(), masses, total);
    }

    private static void RequireUniqueIds(IEnumerable<string> orderedIds)
    {
        string? previous = null;
        foreach (var id in orderedIds)
        {
            GenerationSeed.ValidateIdentifier(id, nameof(id));
            if (StringComparer.Ordinal.Equals(previous, id))
                throw new ArgumentException($"Duplicate identifier '{id}'.");
            previous = id;
        }
    }

    private static ConditionedDomain Enumerate(
        Axis[] axes, FiniteRestriction[] restrictions, int combinationCount, BigInteger requestedTotal)
    {
        var rows = new Row[combinationCount];
        var validTotals = axes.Select(axis => new BigInteger[axis.Choices.Length]).ToArray();
        var validTotal = BigInteger.Zero;
        var coordinates = new int[axes.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            var map = new Dictionary<string, string>(axes.Length, StringComparer.Ordinal);
            var mass = BigInteger.One;
            for (var axis = 0; axis < axes.Length; axis++)
            {
                var coordinate = coordinates[axis];
                map.Add(axes[axis].Id, axes[axis].Choices[coordinate]);
                mass *= axes[axis].Masses[coordinate];
            }

            var choices = new ReadOnlyDictionary<string, string>(map);
            var exclusions = restrictions.Where(rule => !rule.Allows(choices)).Select(rule => rule.Id).ToArray();
            rows[row] = new(choices, mass, exclusions);
            if (exclusions.Length == 0 && mass > BigInteger.Zero)
            {
                validTotal += mass;
                for (var axis = 0; axis < axes.Length; axis++)
                    validTotals[axis][coordinates[axis]] += mass;
            }

            for (var axis = axes.Length - 1; axis >= 0; axis--)
            {
                if (++coordinates[axis] < axes[axis].Choices.Length)
                    break;
                coordinates[axis] = 0;
            }
        }

        var combinations = new FiniteCombination[rows.Length];
        var marginals = new List<FiniteMarginal>();
        var selectable = new List<FiniteCombination>();
        var cumulative = new List<BigInteger>();
        var prefix = BigInteger.Zero;
        for (var index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            var accepted = row.Exclusions.Length == 0 ? row.Mass : BigInteger.Zero;
            var combination = new FiniteCombination(row.Choices, new(row.Mass, requestedTotal),
                validTotal.IsZero ? null : new(accepted, validTotal), Array.AsReadOnly(row.Exclusions));
            combinations[index] = combination;
            if (!accepted.IsZero)
            {
                selectable.Add(combination);
                prefix += accepted;
                cumulative.Add(prefix);
            }
        }

        for (var axis = 0; axis < axes.Length; axis++)
        {
            var entry = axes[axis];
            for (var choice = 0; choice < entry.Choices.Length; choice++)
            {
                marginals.Add(new(entry.Id, entry.Choices[choice], new(entry.Masses[choice], entry.Total),
                    validTotal.IsZero ? null : new(validTotals[axis][choice], validTotal)));
            }
        }

        var status = validTotal.IsZero ? FiniteSearchStatus.ProvenInfeasible : FiniteSearchStatus.ValidDomain;
        var diagnostic = validTotal.IsZero ? "Constraints leave no combination with positive requested mass." : null;
        return new(status, diagnostic, new(validTotal, requestedTotal), combinations,
            marginals.ToArray(), cumulative.ToArray(), selectable.ToArray());
    }
}
