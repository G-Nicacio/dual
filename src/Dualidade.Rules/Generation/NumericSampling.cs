namespace Dualidade.Rules.Generation;

internal static class NumericSampling
{
    // 52 random bits, midpoints of equal cells. Strictly between zero and one in binary64.
    internal static double OpenUnit(GenerationRandom random) => ((random.NextUInt64() >> 12) + 0.5) / 4503599627370496.0;

    internal static void RequireFinite(double value, string parameter)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameter, "Value must be finite.");
    }

    internal static void RequireBounds(double minimum, double maximum)
    {
        RequireFinite(minimum, nameof(minimum));
        RequireFinite(maximum, nameof(maximum));
        if (minimum > maximum)
            throw new ArgumentException("Bounds must be ordered.");
    }

    internal static double Interpolate(double first, double second, double fraction)
    {
        // Anchor a same-sign interpolation at the nearer endpoint to avoid cancellation there.
        var sameSign = Math.Sign(first) == Math.Sign(second);
        if (sameSign && fraction > 0.5)
        {
            (first, second) = (second, first);
            fraction = 1 - fraction;
        }

        // The same-sign difference and the opposite-sign weighted sum both stay finite.
        var value = sameSign
            ? first + (second - first) * fraction
            : first * (1 - fraction) + second * fraction;
        // Explicit diagnostic for an unexpected arithmetic boundary; no clamp or replacement draw.
        if (!double.IsFinite(value) || value < Math.Min(first, second) || value > Math.Max(first, second))
            throw new InvalidOperationException("Interpolation left its finite numeric domain.");
        return value;
    }

    internal static double Fraction(double minimum, double value, double maximum)
    {
        var span = maximum - minimum;
        return double.IsFinite(span)
            ? (value - minimum) / span
            : (value * 0.5 - minimum * 0.5) / (maximum * 0.5 - minimum * 0.5);
    }
}

internal sealed class NormalSampling
{
    internal const int MaximumAttempts = 128;
    private readonly double mean;
    private readonly double sigma;
    private readonly double minimum;
    private readonly double maximum;
    private readonly double lower;
    private readonly double upper;

    internal NormalSampling(double mean, double sigma, double minimum, double maximum)
    {
        NumericSampling.RequireFinite(mean, nameof(mean));
        NumericSampling.RequireFinite(sigma, nameof(sigma));
        if (sigma <= 0)
            throw new ArgumentOutOfRangeException(nameof(sigma), "Standard deviation must be positive.");
        this.mean = mean;
        this.sigma = sigma;
        this.minimum = minimum;
        this.maximum = maximum;
        lower = Standardize(minimum);
        upper = Standardize(maximum);
        if (!(lower < upper))
            throw new ArgumentException("Normal interval collapses in binary64 standardized coordinates.");
        // At very remote tails even the characteristic displacement 1/|z| can be unrepresentable.
        var tail = Math.Max(lower, -upper);
        if (tail >= 1 && tail + 1 / tail == tail)
            throw new ArgumentException("Normal tail exceeds the supported numeric resolution.");
    }

    internal double Sample(GenerationRandom random)
    {
        for (var attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            if (!TryStandardSample(random, out var z))
                continue;
            var value = Math.FusedMultiplyAdd(sigma, z, mean);
            if (!double.IsFinite(value))
                throw new InvalidOperationException("Normal sample is not representable as a finite binary64 value.");
            if (value < minimum || value > maximum)
                continue; // Roundoff at a finite truncation boundary, not a clamp.
            return value;
        }
        throw new InvalidOperationException("Normal sampling exceeded its rejection limit.");
    }

    private double Standardize(double bound)
    {
        if (double.IsInfinity(bound))
            return bound;
        var delta = bound - mean;
        // Avoid intermediate overflow for opposite-sign finite operands when possible.
        var standardized = double.IsFinite(delta) ? delta / sigma : bound / sigma - mean / sigma;
        if (!double.IsFinite(standardized))
            throw new ArgumentException("Normal bound is not representable in standardized coordinates.");
        return standardized;
    }

    private bool TryStandardSample(GenerationRandom random, out double z)
    {
        var mode = Math.Clamp(0.0, lower, upper);
        var width = upper - lower;
        // Tight intervals: uniform envelope of the normal density at its mode inside the interval.
        // The threshold limits variation of log density across the interval.
        if (double.IsFinite(width) && width <= 1 / Math.Max(1, Math.Abs(mode)))
        {
            z = NumericSampling.Interpolate(lower, upper, NumericSampling.OpenUnit(random));
            var absolute = Math.Abs(z);
            var modeAbsolute = Math.Abs(mode);
            var logAcceptance = -(absolute - modeAbsolute) * (0.5 * absolute + 0.5 * modeAbsolute);
            return Math.Log(NumericSampling.OpenUnit(random)) <= logAcceptance;
        }

        // Remote tails: exponential envelope with rate a, acceptance exp(-delta^2/2).
        // Reflection handles the negative tail without a second implementation.
        if (lower >= 1 || upper <= -1)
        {
            var reflect = upper <= -1;
            var a = reflect ? -upper : lower;
            var b = reflect ? -lower : upper;
            var delta = -Math.Log(NumericSampling.OpenUnit(random)) / a;
            var positive = a + delta;
            z = reflect ? -positive : positive;
            return positive <= b && Math.Log(NumericSampling.OpenUnit(random)) <= -0.5 * delta * delta;
        }

        // Central or unbounded interval: Box-Muller, one output and no hidden cached state.
        var radius = Math.Sqrt(-2 * Math.Log(NumericSampling.OpenUnit(random)));
        z = radius * Math.Cos(2 * Math.PI * NumericSampling.OpenUnit(random));
        return z >= lower && z <= upper;
    }
}
