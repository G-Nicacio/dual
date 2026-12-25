using Dualidade.Rules.Generation;
using Xunit.Abstractions;

namespace Dualidade.Tests;

public sealed class GenerationDistributionTests(ITestOutputHelper output)
{
    private const int SampleCount = 65_536;
    private const double Tolerance = 0.01;

    [Fact]
    public void FixedAndDegenerateSelectionsDoNotConsumeRandomness()
    {
        var random = CreateStream(0);
        Assert.Equal(42, new FixedDistribution<int>(42).Sample());

        var distribution = new CategoricalDistribution([new("zero", -0.0), new("only", double.Epsilon)]);
        Assert.Equal("only", distribution.Sample(random));
        Assert.Equal(CreateStream(0).NextUInt64(), random.NextUInt64());
    }

    [Fact]
    public void CategoryOrderAndSourceMutationDoNotAffectTheDistribution()
    {
        WeightedCategory[] entries = [new("B", 2), new("z", 0), new("a", 1), new("á", 4)];
        var forward = new CategoricalDistribution(entries);
        var reverse = new CategoricalDistribution(entries.Reverse());
        entries[0] = new("changed", 100);

        var first = CreateStream(0);
        var second = CreateStream(0);
        for (var draw = 0; draw < 256; draw++)
        {
            var observed = forward.Sample(first);
            Assert.Equal(reverse.Sample(second), observed);
            Assert.NotEqual("z", observed);
        }

        Assert.Equal(first.NextUInt64(), second.NextUInt64());
    }

    [Fact]
    public void TicketAtPrefixSelectsNextCategoryAndOutOfRangeTicketIsRetried()
    {
        var distribution = new CategoricalDistribution([new("b", 1), new("a", 2)]);
        var actual = CreateStream(0);
        var control = CreateStream(0);
        Assert.Equal(2UL, control.NextUInt64() & 3UL);
        Assert.Equal(3UL, control.NextUInt64() & 3UL);
        Assert.Equal(1UL, control.NextUInt64() & 3UL);

        Assert.Equal("b", distribution.Sample(actual));
        Assert.Equal("a", distribution.Sample(actual));
        Assert.Equal(control.NextUInt64(), actual.NextUInt64());
    }

    [Theory]
    [InlineData(1.0, 1.0, 0.5)]
    [InlineData(1.0, 3.0, 0.25)]
    [InlineData(double.MaxValue, double.MaxValue, 0.5)]
    [InlineData(double.Epsilon, 3 * double.Epsilon, 0.25)]
    public void ObservedFrequenciesMatchExactWeights(double first, double second, double expected)
    {
        var distribution = new CategoricalDistribution([new("zero", 0), new("a", first), new("b", second)]);
        var random = CreateStream(0x2026_1209);
        var count = 0;
        for (var draw = 0; draw < SampleCount; draw++)
        {
            var result = distribution.Sample(random);
            Assert.NotEqual("zero", result);
            if (result == "a")
                count++;
        }

        CheckFrequency($"weights ({first:R}, {second:R}), a", count, expected);
    }

    [Fact]
    public void WideWeightRangeKeepsTheTieBetweenTheDominantCategories()
    {
        var distribution = new CategoricalDistribution(
            [new("A", double.MaxValue), new("z", double.Epsilon), new("a", double.MaxValue)]);
        var random = CreateStream(0x2026_1209);
        var count = 0;
        for (var draw = 0; draw < SampleCount; draw++)
        {
            if (distribution.Sample(random) == "A")
                count++;
        }

        CheckFrequency("wide weight range, A", count, 0.5);
    }

    [Fact]
    public void TwoCategoryStreamsHaveTheExpectedJointFrequencies()
    {
        var seed = new GenerationSeed(0x2026_1209, 1, "rules/v1", "catalog/v1", "template/v1");
        var first = seed.CreateStream("receita/á", 0, "first");
        var second = seed.CreateStream("receita/á", 0, "second");
        var distribution = new CategoricalDistribution([new("a", 1), new("b", 1)]);
        var counts = new int[4];
        for (var draw = 0; draw < SampleCount; draw++)
        {
            var left = distribution.Sample(first) == "a" ? 0 : 2;
            var right = distribution.Sample(second) == "a" ? 0 : 1;
            counts[left + right]++;
        }

        for (var index = 0; index < counts.Length; index++)
            CheckFrequency($"joint cell {index}", counts[index], 0.25);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidWeightsIdentifyTheCategory(double weight)
    {
        var error = Assert.Throws<ArgumentException>(
            () => new CategoricalDistribution([new("valid", 1), new("invalid", weight)]));
        Assert.Equal("categories", error.ParamName);
        Assert.Contains("'invalid'", error.Message);
    }

    [Fact]
    public void EmptyZeroOnlyAndDuplicateCategoriesAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new CategoricalDistribution(null!));
        Assert.Throws<ArgumentException>(() => new CategoricalDistribution([]));
        Assert.Throws<ArgumentException>(() => new CategoricalDistribution([new("a", 0), new("b", 0)]));
        var duplicate = Assert.Throws<ArgumentException>(
            () => new CategoricalDistribution([new("a", 1), new("a", 0)]));
        Assert.Contains("Duplicate category 'a'", duplicate.Message);
        Assert.Throws<ArgumentException>(() => new CategoricalDistribution([new(" ", 1)]));
        Assert.Throws<ArgumentException>(() => new CategoricalDistribution([new("\uD800", 1)]));
        var distribution = new CategoricalDistribution([new("a", 1)]);
        Assert.Throws<ArgumentNullException>(() => distribution.Sample(null!));
    }

    private void CheckFrequency(string fixture, int count, double expected)
    {
        // For ideal independent draws, Hoeffding bounds a 1-point deviation by 2e^(-2n*0.01^2).
        // At n = 65,536 this is below 0.000005 per cell. Fixed seeds make the checks repeatable.
        var observed = (double)count / SampleCount;
        output.WriteLine($"{fixture}: {count}/{SampleCount} = {observed:P4}; expected {expected:P0} ± {Tolerance:P0}");
        Assert.InRange(observed, expected - Tolerance, expected + Tolerance);
    }

    private static GenerationRandom CreateStream(ulong seed) =>
        new GenerationSeed(seed, 1, "rules/v1", "catalog/v1", "template/v1")
            .CreateStream("receita/á", 0, "classe");
}
