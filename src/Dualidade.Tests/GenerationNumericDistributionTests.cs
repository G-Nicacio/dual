using Dualidade.Rules.Generation;
using Xunit.Abstractions;

namespace Dualidade.Tests;

public sealed class GenerationNumericDistributionTests(ITestOutputHelper output)
{
    private const int SampleCount = 32_768;

    [Fact]
    public void FixedAndDegenerateIntervalsDoNotConsumeRandomness()
    {
        var random = CreateStream();
        Assert.Equal(7.0, new FixedNumericDistribution(7).Sample(random));
        Assert.Equal(7.0, new UniformDistribution(7, 7).Sample(random));
        Assert.Equal(7.0, new TriangularDistribution(7, 7, 7).Sample(random));
        Assert.Equal(CreateStream().NextUInt64(), random.NextUInt64());
    }

    [Fact]
    public void UniformConsumesOneWordAndUsesTheDocumentedMidpointGrid()
    {
        var random = CreateStream();
        var control = CreateStream();
        var expected = ((control.NextUInt64() >> 12) + 0.5) / 4503599627370496.0;
        Assert.Equal(expected, new UniformDistribution(0, 1).Sample(random));
        Assert.Equal(control.NextUInt64(), random.NextUInt64());
        Assert.InRange(expected, double.Epsilon, Math.BitDecrement(1));
    }

    [Fact]
    public void UniformHasExpectedMeanVarianceAndQuarterFrequency()
    {
        var stats = Measure(new UniformDistribution(-2, 2), -2, 2, -1);
        Assert.InRange(stats.Mean, -0.04, 0.04);
        Assert.InRange(stats.Variance, 1.29, 1.38);
        Assert.InRange(stats.FractionBelow, 0.235, 0.265);
    }

    [Theory]
    [InlineData(0.0, 2.0)]
    [InlineData(3.0, 3.0)]
    [InlineData(6.0, 4.0)]
    public void TriangularSupportsInteriorAndEndpointModes(double mode, double mean)
    {
        var stats = Measure(new TriangularDistribution(0, mode, 6), 0, 6, 3);
        Assert.InRange(stats.Mean, mean - 0.05, mean + 0.05);
        var variance = (36 - 6 * mode + mode * mode) / 18;
        Assert.InRange(stats.Variance, variance - 0.07, variance + 0.07);
    }

    [Fact]
    public void TriangularSampleAtTheModeReturnsTheExactMode()
    {
        const double mode = 0.6978823085091764;
        var random = new GenerationSeed(0x2026_1210, 1, "rules/v1", "catalog/v1", "template/v1")
            .CreateStream("numeric-fixture", 1, "continuous");

        var distribution = new TriangularDistribution(double.Epsilon, mode, 3);
        Assert.Equal(mode, distribution.Sample(random));
    }

    [Fact]
    public void UniformAndTriangularSupportFiniteBoundsWhoseSpanOverflows()
    {
        var random = CreateStream();
        var uniform = new UniformDistribution(-double.MaxValue, double.MaxValue);
        var triangular = new TriangularDistribution(-double.MaxValue, 0, double.MaxValue);
        for (var draw = 0; draw < 256; draw++)
        {
            Assert.InRange(uniform.Sample(random), -double.MaxValue, double.MaxValue);
            Assert.InRange(triangular.Sample(random), -double.MaxValue, double.MaxValue);
        }
    }

    [Fact]
    public void TruncatedNormalHasConditionalMomentsInsteadOfClampedEndpoints()
    {
        // N(0,1) conditioned on [-1,1]: variance ~0.291125, zero mean.
        var stats = Measure(new TruncatedNormalDistribution(0, 1, -1, 1), -1, 1, 0);
        Assert.InRange(stats.Mean, -0.02, 0.02);
        Assert.InRange(stats.Variance, 0.275, 0.307);
        Assert.InRange(stats.FractionBelow, 0.485, 0.515);
        Assert.Equal(0, stats.EndpointCount);
    }

    [Fact]
    public void RemoteNormalTailsAreSampledWithoutUnboundedRejection()
    {
        // Mean of N(0,1) conditioned on [8,9] is approximately 8.12119.
        var positive = new TruncatedNormalDistribution(0, 1, 8, 9);
        var negative = new TruncatedNormalDistribution(0, 1, -9, -8);
        var stats = Measure(positive, 8, 9, 8.1);
        Assert.InRange(stats.Mean, 8.111, 8.132);
        var first = CreateStream();
        var second = CreateStream();
        for (var draw = 0; draw < 256; draw++)
            Assert.Equal(positive.Sample(first), -negative.Sample(second));
    }

    [Fact]
    public void NarrowTruncationDoesNotBecomeAClampOrAnInfiniteLoop()
    {
        var stats = Measure(new TruncatedNormalDistribution(0, 1, 9, 9.0001), 9, 9.0001, 9.00005);
        Assert.InRange(stats.Mean, 9.000048, 9.000052);
        Assert.InRange(stats.FractionBelow, 0.48, 0.52);
        Assert.Equal(0, stats.EndpointCount);
    }

    [Fact]
    public void LognormalUsesLogSpaceParametersAndSupportsTruncation()
    {
        // For ln(X) ~ N(0, 0.5^2), E[X] = exp(0.125); median = 1.
        var stats = Measure(new LognormalDistribution(0, 0.5), 0, double.MaxValue, 1);
        Assert.InRange(stats.Mean, Math.Exp(0.125) - 0.025, Math.Exp(0.125) + 0.025);
        Assert.InRange(stats.FractionBelow, 0.485, 0.515);
        var bounded = Measure(new LognormalDistribution(0, 1, Math.Exp(-1), Math.Exp(1)), Math.Exp(-1), Math.Exp(1), 1);
        Assert.InRange(bounded.FractionBelow, 0.485, 0.515);
        Assert.Equal(0, bounded.EndpointCount);
    }

    [Theory]
    [InlineData(null, 10.0, 10.0)]
    [InlineData(5.0, null, 5.0)]
    [InlineData(7.0, null, 7.0)]
    [InlineData(5.0, 10.0, 10.0)]
    [InlineData(5.0, 10.0, 5.0)]
    public void LognormalPreservesAnExplicitEndpointReachedInLogSpace(double? minimum, double? maximum, double endpoint)
    {
        var logEndpoint = Math.Log(endpoint);
        output.WriteLine($"endpoint={endpoint:R}; log={logEndpoint:R}; exp(log)={Math.Exp(logEndpoint):R}");
        var distribution = new LognormalDistribution(logEndpoint, 1e-18, minimum, maximum);
        var random = CreateStream();
        for (var draw = 0; draw < 16; draw++)
            Assert.Equal(endpoint, distribution.Sample(random));
    }

    [Fact]
    public void NarrowLognormalBoundsPreserveEndpointsWithoutExtraRandomDraws()
    {
        const double maximum = 10;
        var minimum = maximum;
        for (var step = 0; step < 8; step++)
            minimum = Math.BitDecrement(minimum);

        var lowerLog = Math.Log(minimum);
        var upperLog = Math.Log(maximum);
        Assert.True(lowerLog < upperLog);
        var lognormal = new LognormalDistribution(upperLog, 1e-18, minimum, maximum);
        var normal = new TruncatedNormalDistribution(upperLog, 1e-18, lowerLog, upperLog);
        var random = CreateStream();
        var control = CreateStream();

        Assert.Equal(upperLog, normal.Sample(control));
        Assert.Equal(maximum, lognormal.Sample(random));
        Assert.Equal(control.NextUInt64(), random.NextUInt64());
    }

    [Fact]
    public void LognormalKeepsTheExponentialForInteriorAndUnboundedSamples()
    {
        var upperLog = Math.Log(10);
        var innerLog = Math.BitDecrement(upperLog);
        var bounded = new LognormalDistribution(innerLog, 1e-18, 5, 10);
        var unbounded = new LognormalDistribution(upperLog, 1e-18);

        Assert.Equal(Math.Exp(innerLog), bounded.Sample(CreateStream()));
        Assert.Equal(Math.Exp(upperLog), unbounded.Sample(CreateStream()));
    }

    [Fact]
    public void LognormalSupportsEitherOneSidedBound()
    {
        var low = new LognormalDistribution(0, 1, Math.Exp(4));
        var high = new LognormalDistribution(0, 1, maximum: Math.Exp(-4));
        var random = CreateStream();
        for (var draw = 0; draw < 256; draw++)
        {
            Assert.InRange(low.Sample(random), Math.Exp(4), double.MaxValue);
            Assert.InRange(high.Sample(random), double.Epsilon, Math.Exp(-4));
        }
    }

    [Fact]
    public void MixtureUsesCategoricalWeightsAndIsIndependentOfInputOrder()
    {
        WeightedNumericComponent[] components =
        [
            new("a", 1, new FixedNumericDistribution(0)),
            new("b", 3, new UniformDistribution(10, 12)),
            new("z", 0, new FixedNumericDistribution(-100))
        ];
        var forward = new NumericMixtureDistribution(components);
        var reverse = new NumericMixtureDistribution(components.Reverse());
        components[0] = new("changed", 1, new FixedNumericDistribution(99));
        var first = CreateStream();
        var second = CreateStream();
        for (var draw = 0; draw < 256; draw++)
            Assert.Equal(forward.Sample(first), reverse.Sample(second));
        Assert.Equal(first.NextUInt64(), second.NextUInt64());
        var stats = Measure(forward, 0, 12, 5);
        Assert.InRange(stats.FractionBelow, 0.235, 0.265);
        Assert.InRange(stats.Mean, 8.10, 8.40);
    }

    [Fact]
    public void MixtureSupportsNestedAndDegenerateComponentsWithDepthLimit()
    {
        NumericDistribution nested = new FixedNumericDistribution(42);
        for (var depth = 1; depth < NumericMixtureDistribution.MaximumDepth; depth++)
            nested = new NumericMixtureDistribution([new("only", 1, nested)]);
        var random = CreateStream();
        Assert.Equal(42.0, nested.Sample(random));
        Assert.Equal(CreateStream().NextUInt64(), random.NextUInt64());
        Assert.Throws<ArgumentException>(() => new NumericMixtureDistribution([new("only", 1, nested)]));
    }

    [Fact]
    public void InvalidNumericParametersAndEmptyDomainsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedNumericDistribution(double.NaN));
        Assert.Throws<ArgumentException>(() => new UniformDistribution(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformDistribution(0, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TriangularDistribution(0, 3, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TriangularDistribution(0, double.NaN, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TruncatedNormalDistribution(0, 0, -1, 1));
        Assert.Throws<ArgumentException>(() => new TruncatedNormalDistribution(0, 1, 1, 1));
        Assert.Throws<ArgumentException>(() => new TruncatedNormalDistribution(0, 1, 1e20, 2e20));
        Assert.Throws<ArgumentException>(() => new TruncatedNormalDistribution(1e100, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LognormalDistribution(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LognormalDistribution(0, 1, minimum: 0));
        Assert.Throws<ArgumentException>(() => new LognormalDistribution(0, 1, 3, 2));
        Assert.Throws<ArgumentException>(() => new NumericMixtureDistribution([]));
        Assert.Throws<ArgumentException>(() => new NumericMixtureDistribution([new("a", 0, new FixedNumericDistribution(0))]));
        Assert.Throws<ArgumentException>(() => new NumericMixtureDistribution([new("a", 1, null!)]));
        Assert.Throws<ArgumentException>(() => new NumericMixtureDistribution([new("a", 1, new FixedNumericDistribution(0)), new("a", 1, new FixedNumericDistribution(1))]));
    }

    [Fact]
    public void UnrepresentableLognormalOutputFailsInsteadOfClampingOrRerolling()
    {
        Assert.Throws<InvalidOperationException>(() => new LognormalDistribution(1000, 0.01).Sample(CreateStream()));
        Assert.Throws<InvalidOperationException>(() => new LognormalDistribution(-1000, 0.01).Sample(CreateStream()));
    }

    [Fact]
    public void IntegerProjectionIsExplicitAndRejectsOverflowOrOutOfDomain()
    {
        Assert.Equal(2L, GenerationNumericProjection.ToInt64(2.5, MidpointRounding.ToEven, 0, 10));
        Assert.Equal(3L, GenerationNumericProjection.ToInt64(2.5, MidpointRounding.AwayFromZero, 0, 10));
        Assert.Equal(-3L, GenerationNumericProjection.ToInt64(-2.5, MidpointRounding.AwayFromZero, -10, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => GenerationNumericProjection.ToInt64(10.6, MidpointRounding.ToEven, 0, 10));
        Assert.Throws<OverflowException>(() => GenerationNumericProjection.ToInt64(double.MaxValue, MidpointRounding.ToEven, long.MinValue, long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => GenerationNumericProjection.ToInt64(double.NaN, MidpointRounding.ToEven, 0, 10));
        Assert.Throws<ArgumentException>(() => GenerationNumericProjection.ToInt64(1, MidpointRounding.ToEven, 2, 1));
    }

    [Fact]
    public void IndependentStreamsReproduceContinuousSamplesInEitherOrder()
    {
        var seed = new GenerationSeed(17, 1, "rules/v1", "catalog/v1", "template/v1");
        var distribution = new LognormalDistribution(8, 0.5, 1, 100_000);
        double[] first = Enumerable.Range(0, 64).Select(i => distribution.Sample(seed.CreateStream("recipe", (ulong)i, "energy"))).ToArray();
        double[] second = Enumerable.Range(0, 64).Reverse().AsParallel().Select(i => (Index: i, Value: distribution.Sample(seed.CreateStream("recipe", (ulong)i, "energy"))))
            .ToArray().OrderBy(item => item.Index).Select(item => item.Value).ToArray();
        Assert.Equal(first, second);
    }

    private (double Mean, double Variance, double FractionBelow, int EndpointCount) Measure(NumericDistribution distribution, double minimum, double maximum, double threshold)
    {
        // Fixed seeds; tolerances are several standard errors for the ideal fixtures,
        // deliberately wider than floating point differences. Welford avoids cancellation.
        var random = CreateStream();
        double mean = 0, m2 = 0;
        int below = 0, endpoints = 0;
        for (var draw = 1; draw <= SampleCount; draw++)
        {
            var value = distribution.Sample(random);
            Assert.InRange(value, minimum, maximum);
            var delta = value - mean;
            mean += delta / draw;
            m2 += delta * (value - mean);
            if (value < threshold)
                below++;
            if (value == minimum || value == maximum)
                endpoints++;
        }
        var variance = m2 / SampleCount;
        var fraction = (double)below / SampleCount;
        output.WriteLine($"{distribution.GetType().Name}: mean={mean:R}; variance={variance:R}; below={fraction:P4}; endpoints={endpoints}");
        return (mean, variance, fraction, endpoints);
    }

    private static GenerationRandom CreateStream() => new GenerationSeed(0x2026_1210, 1, "rules/v1", "catalog/v1", "template/v1")
        .CreateStream("numeric-fixture", 0, "continuous");
}
