namespace Dualidade.Rules.Generation;

// Pure numeric distributions. Parameters and samples are binary64; field-specific domains
// and integer projection are explicit, not implicit demographic or RPG rules.
public abstract class NumericDistribution
{
    private protected NumericDistribution() { }

    internal virtual int Depth => 1;
    public abstract double Sample(GenerationRandom random);
}

public sealed class FixedNumericDistribution : NumericDistribution
{
    private readonly FixedDistribution<double> fixedValue;

    public FixedNumericDistribution(double value)
    {
        NumericSampling.RequireFinite(value, nameof(value));
        fixedValue = new(value);
    }

    public override double Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return fixedValue.Sample();
    }
}

public sealed class UniformDistribution : NumericDistribution
{
    public UniformDistribution(double minimum, double maximum)
    {
        NumericSampling.RequireBounds(minimum, maximum);
        Minimum = minimum;
        Maximum = maximum;
    }

    public double Minimum { get; }
    public double Maximum { get; }

    public override double Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return Minimum == Maximum ? Minimum : NumericSampling.Interpolate(Minimum, Maximum, NumericSampling.OpenUnit(random));
    }
}

public sealed class TriangularDistribution : NumericDistribution
{
    private readonly double modeFraction;

    public TriangularDistribution(double minimum, double mode, double maximum)
    {
        NumericSampling.RequireBounds(minimum, maximum);
        NumericSampling.RequireFinite(mode, nameof(mode));
        if (mode < minimum || mode > maximum)
            throw new ArgumentOutOfRangeException(nameof(mode), "Mode must be within the bounds.");
        Minimum = minimum;
        Mode = mode;
        Maximum = maximum;
        modeFraction = minimum == maximum ? 0 : NumericSampling.Fraction(minimum, mode, maximum);
    }

    public double Minimum { get; }
    public double Mode { get; }
    public double Maximum { get; }

    public override double Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (Minimum == Maximum)
            return Minimum;

        var u = NumericSampling.OpenUnit(random);
        // Interpolate on the appropriate leg; this avoids squaring the full span.
        return u < modeFraction
            ? NumericSampling.Interpolate(Minimum, Mode, Math.Sqrt(u / modeFraction))
            : NumericSampling.Interpolate(Maximum, Mode, Math.Sqrt((1 - u) / (1 - modeFraction)));
    }
}

public sealed class TruncatedNormalDistribution : NumericDistribution
{
    private readonly NormalSampling sampler;

    public TruncatedNormalDistribution(double mean, double standardDeviation, double minimum, double maximum)
    {
        NumericSampling.RequireBounds(minimum, maximum);
        if (minimum == maximum)
            throw new ArgumentException("A truncated normal requires a nonempty interval; use a fixed distribution instead.");
        sampler = new(mean, standardDeviation, minimum, maximum);
    }

    public override double Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return sampler.Sample(random);
    }
}

public sealed class LognormalDistribution : NumericDistribution
{
    private readonly NormalSampling sampler;
    private readonly double? minimum;
    private readonly double? maximum;
    private readonly double lowerLogBound;
    private readonly double upperLogBound;

    // logMean and logStandardDeviation parameterize ln(X), not the arithmetic mean of X.
    // Null means no explicit bound; zero is not a positive lognormal bound.
    public LognormalDistribution(double logMean, double logStandardDeviation, double? minimum = null, double? maximum = null)
    {
        ValidateBound(minimum, nameof(minimum));
        ValidateBound(maximum, nameof(maximum));
        if (minimum.HasValue && maximum.HasValue && minimum.Value >= maximum.Value)
            throw new ArgumentException("Lognormal bounds must define a nonempty interval.");
        this.minimum = minimum;
        this.maximum = maximum;
        lowerLogBound = minimum.HasValue ? Math.Log(minimum.Value) : double.NegativeInfinity;
        upperLogBound = maximum.HasValue ? Math.Log(maximum.Value) : double.PositiveInfinity;
        sampler = new(logMean, logStandardDeviation, lowerLogBound, upperLogBound);
    }

    public override double Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var logSample = sampler.Sample(random);
        // The sampler accepts the quantized log bounds. Preserve the configured values at those exact endpoints.
        if (minimum is double lowerEndpoint && logSample == lowerLogBound)
            return lowerEndpoint;
        if (maximum is double upperEndpoint && logSample == upperLogBound)
            return upperEndpoint;

        var result = Math.Exp(logSample);
        // Do not silently condition an unbounded lognormal on machine representability.
        if (!double.IsFinite(result) || result <= 0 ||
            (minimum.HasValue && result < minimum.Value) || (maximum.HasValue && result > maximum.Value))
            throw new InvalidOperationException("Lognormal sample is outside its representable positive domain or configured bounds.");
        return result;
    }

    private static void ValidateBound(double? bound, string parameter)
    {
        if (bound.HasValue && (!double.IsFinite(bound.Value) || bound.Value <= 0))
            throw new ArgumentOutOfRangeException(parameter, "Lognormal bounds must be finite and positive.");
    }
}

public readonly record struct WeightedNumericComponent(string Id, double Weight, NumericDistribution Distribution);

public sealed class NumericMixtureDistribution : NumericDistribution
{
    // Engineering limit, not a restriction of the RPG. A path samples at most 16 levels.
    public const int MaximumDepth = 16;
    private readonly CategoricalDistribution selector;
    private readonly Dictionary<string, NumericDistribution> components;

    public NumericMixtureDistribution(IEnumerable<WeightedNumericComponent> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        var entries = components.ToArray();
        selector = new(entries.Select(entry => new WeightedCategory(entry.Id, entry.Weight)));
        this.components = new(StringComparer.Ordinal);
        var depth = 1;
        foreach (var entry in entries)
        {
            if (entry.Distribution is null)
                throw new ArgumentException($"Component '{entry.Id}' requires a distribution.", nameof(components));
            depth = Math.Max(depth, entry.Distribution.Depth + 1);
            if (depth > MaximumDepth)
                throw new ArgumentException("Numeric mixture exceeds its maximum nesting depth.", nameof(components));
            this.components.Add(entry.Id, entry.Distribution);
        }
        Depth = depth;
    }

    internal override int Depth { get; }

    public override double Sample(GenerationRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return components[selector.Sample(random)].Sample(random);
    }
}

public static class GenerationNumericProjection
{
    // Continuous sampling and rounding are separate operations. No implicit clamping or reroll.
    public static long ToInt64(double value, MidpointRounding rounding, long minimum, long maximum)
    {
        NumericSampling.RequireFinite(value, nameof(value));
        if (minimum > maximum)
            throw new ArgumentException("Integer bounds must be ordered.");
        var rounded = checked((long)Math.Round(value, 0, rounding));
        if (rounded < minimum || rounded > maximum)
            throw new ArgumentOutOfRangeException(nameof(value), "Rounded value is outside the requested integer domain.");
        return rounded;
    }
}
