using System.Numerics;
using Dualidade.Rules.Generation;
using Xunit.Abstractions;

namespace Dualidade.Tests;

public sealed class FiniteConditioningTests(ITestOutputHelper output)
{
    internal static readonly FiniteRestriction NoDemonMartial = new("demon-martial",
        choices => choices["race"] != "demon" || choices["class"] != "martial");

    internal static FiniteChoiceAxis Race() => new("race", [new("human", 7), new("demon", 3)]);
    internal static FiniteChoiceAxis Class() => new("class", [new("supernatural", 1), new("martial", 1)]);
    internal static FiniteChoiceAxis Martial() => new("class", [new("martial", 1)]);

    [Fact]
    public void Qa01KeepsRequestedWeightsAndExplainsDemonExclusion()
    {
        var domain = FiniteConditioning.Build([Race(), Martial()], [NoDemonMartial]);
        Assert.Equal(FiniteSearchStatus.ValidDomain, domain.Status);
        AssertRatio(domain.ValidMass, 7, 10);
        var demon = Find(domain, "demon", "martial");
        AssertRatio(demon.Requested, 3, 10);
        AssertRatio(demon.Effective, 0, 1);
        Assert.Equal(["demon-martial"], demon.Exclusions);
        AssertRatio(Marginal(domain, "race", "human").Effective, 1, 1);
        AssertRatio(Marginal(domain, "race", "demon").Requested, 3, 10);
        AssertRatio(Marginal(domain, "race", "demon").Effective, 0, 1);
        var stream = Stream();
        Assert.Equal("human", domain.Sample(stream).Choices["race"]);
        Assert.Equal(Stream().NextUInt64(), stream.NextUInt64());
    }

    [Fact]
    public void JointProbabilityAndMarginalsAreComputedAfterConditioning()
    {
        var domain = FiniteConditioning.Build([Race(), Class()], [NoDemonMartial]);
        AssertRatio(domain.ValidMass, 17, 20);
        AssertRatio(Find(domain, "human", "martial").Requested, 7, 20);
        AssertRatio(Find(domain, "human", "supernatural").Requested, 7, 20);
        AssertRatio(Find(domain, "demon", "martial").Requested, 3, 20);
        AssertRatio(Find(domain, "demon", "supernatural").Requested, 3, 20);
        AssertRatio(Find(domain, "human", "martial").Effective, 7, 17);
        AssertRatio(Find(domain, "human", "supernatural").Effective, 7, 17);
        AssertRatio(Find(domain, "demon", "supernatural").Effective, 3, 17);
        AssertRatio(Find(domain, "demon", "martial").Effective, 0, 1);
        AssertRatio(Marginal(domain, "race", "human").Effective, 14, 17);
        AssertRatio(Marginal(domain, "race", "demon").Effective, 3, 17);
        AssertRatio(Marginal(domain, "class", "martial").Effective, 7, 17);
        AssertRatio(Marginal(domain, "class", "supernatural").Effective, 10, 17);
    }

    [Fact]
    public void ObservedJointFrequenciesMatchConditionedMasses()
    {
        const int samples = 65_536;
        const double tolerance = 0.01;
        var domain = FiniteConditioning.Build([Race(), Class()], [NoDemonMartial]);
        var stream = Stream();
        var counts = new Dictionary<(string Race, string Class), int>();
        for (var index = 0; index < samples; index++)
        {
            var result = domain.Sample(stream);
            var key = (result.Choices["race"], result.Choices["class"]);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        Assert.False(counts.ContainsKey(("demon", "martial")));
        foreach (var (key, count) in counts.OrderBy(entry => entry.Key.Race).ThenBy(entry => entry.Key.Class))
            output.WriteLine($"{key.Race}/{key.Class}: {count}/{samples} = {(double)count / samples:P4}");
        // Hoeffding: 2 exp(-2 n 0.01^2) < 0.000005 per cell under ideal independent draws.
        Assert.InRange((double)counts[("human", "martial")] / samples, 7.0 / 17 - tolerance, 7.0 / 17 + tolerance);
        Assert.InRange((double)counts[("human", "supernatural")] / samples, 7.0 / 17 - tolerance, 7.0 / 17 + tolerance);
        Assert.InRange((double)counts[("demon", "supernatural")] / samples, 3.0 / 17 - tolerance, 3.0 / 17 + tolerance);
    }

    [Fact]
    public void CompleteExclusionPreservesEveryReasonAndRequestedProbability()
    {
        var domain = FiniteConditioning.Build([Race()], [new("z", _ => false), new("a", _ => false)]);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, domain.Status);
        AssertRatio(domain.ValidMass, 0, 1);
        Assert.All(domain.Combinations, combination =>
        {
            Assert.Null(combination.Effective);
            Assert.Equal(["a", "z"], combination.Exclusions);
        });
        AssertRatio(Marginal(domain, "race", "human").Requested, 7, 10);
        Assert.Throws<InvalidOperationException>(() => domain.Sample(Stream()));
    }

    [Fact]
    public void ExtremeProductsAndZeroWeightsRemainExact()
    {
        var domain = FiniteConditioning.Build(
            [new("x", [new("huge", double.MaxValue), new("tiny", double.Epsilon), new("zero", 0)]),
             new("y", [new("huge", double.MaxValue), new("tiny", double.Epsilon)])],
            [new("reject-huge", c => c["x"] != "huge" && c["y"] != "huge")]);
        Assert.Equal(FiniteSearchStatus.ValidDomain, domain.Status);
        var mass = Assert.IsType<ExactProbability>(domain.ValidMass);
        Assert.Equal(BigInteger.One, mass.Numerator);
        var axisTotal = (((BigInteger.One << 53) - 1) << 2045) + 1;
        Assert.Equal(axisTotal * axisTotal, mass.Denominator);
        AssertRatio(Marginal(domain, "x", "zero").Effective, 0, 1);
        Assert.Equal("tiny", domain.Sample(Stream()).Choices["x"]);
    }

    [Fact]
    public void ExactTicketsSampleAcrossSeveralWordsWithoutDroppingEitherCombination()
    {
        var domain = FiniteConditioning.Build(
            [new("x", [new("huge", double.MaxValue), new("tiny", double.Epsilon)]),
             new("y", [new("huge", double.MaxValue), new("tiny", double.Epsilon)])],
            [new("different", c => c["x"] != c["y"])]);
        AssertRatio(Marginal(domain, "x", "huge").Effective, 1, 2);
        AssertRatio(Marginal(domain, "x", "tiny").Effective, 1, 2);
        var stream = Stream();
        var first = Stream();
        var combinations = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < 64; index++)
        {
            var result = domain.Sample(stream);
            Assert.Equal(result.Choices.ToArray(), domain.Sample(first).Choices.ToArray());
            Assert.NotEqual(result.Choices["x"], result.Choices["y"]);
            combinations.Add(result.Choices["x"]);
        }

        Assert.Equal(2, combinations.Count);
    }

    [Fact]
    public void OrderOfInputsDoesNotChangeResultsOrSamples()
    {
        var axes = new[] { Race(), Class() };
        FiniteRestriction[] rules = [NoDemonMartial, new("another", _ => true)];
        var first = FiniteConditioning.Build(axes, rules);
        var second = FiniteConditioning.Build(axes.Reverse().Select(axis => new FiniteChoiceAxis(axis.Id,
            axis.Choices.Reverse().ToArray())), rules.Reverse());
        Assert.Equal(first.Marginals, second.Marginals);
        var firstRandom = Stream();
        var secondRandom = Stream();
        for (var draw = 0; draw < 256; draw++)
            Assert.Equal(first.Sample(firstRandom).Choices.ToArray(), second.Sample(secondRandom).Choices.ToArray());
        Assert.Equal(firstRandom.NextUInt64(), secondRandom.NextUInt64());
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0.0)]
    public void InvalidWeightsAreDistinguishedFromInfeasibility(double weight)
    {
        var domain = FiniteConditioning.Build([new("x", [new("a", weight)])], []);
        Assert.Equal(FiniteSearchStatus.InvalidConfiguration, domain.Status);
        Assert.Null(domain.ValidMass);
    }

    [Fact]
    public void DuplicateAndEmptyDimensionsAreInvalid()
    {
        Assert.Equal(FiniteSearchStatus.InvalidConfiguration, FiniteConditioning.Build([], []).Status);
        Assert.Equal(FiniteSearchStatus.InvalidConfiguration, FiniteConditioning.Build([Race(), Race()], []).Status);
        Assert.Equal(FiniteSearchStatus.InvalidConfiguration,
            FiniteConditioning.Build([new("x", [new("a", 1), new("a", 0)])], []).Status);
        Assert.Equal(FiniteSearchStatus.InvalidConfiguration,
            FiniteConditioning.Build([Race()], [NoDemonMartial, NoDemonMartial]).Status);
    }

    [Fact]
    public void EnumerationLimitYieldsNoPartialProbabilitiesOrPredicateCalls()
    {
        var domain = FiniteConditioning.Build([Race(), Class()],
            [new("unreached", _ => throw new InvalidOperationException())], combinationLimit: 3);
        Assert.Equal(FiniteSearchStatus.ComputationalLimit, domain.Status);
        Assert.Null(domain.ValidMass);
        Assert.Empty(domain.Combinations);
        Assert.Empty(domain.Marginals);
        Assert.Equal(FiniteSearchStatus.ValidDomain,
            FiniteConditioning.Build([Race(), Class()], [], combinationLimit: 4).Status);
    }

    private static FiniteMarginal Marginal(ConditionedDomain domain, string axis, string choice) =>
        Assert.Single(domain.Marginals, m => m.AxisId == axis && m.ChoiceId == choice);

    private static FiniteCombination Find(ConditionedDomain domain, string race, string @class) =>
        Assert.Single(domain.Combinations, c => c.Choices["race"] == race && c.Choices["class"] == @class);

    private static void AssertRatio(ExactProbability? probability, long numerator, long denominator)
    {
        var value = Assert.IsType<ExactProbability>(probability);
        Assert.Equal(new BigInteger(numerator), value.Numerator);
        Assert.Equal(new BigInteger(denominator), value.Denominator);
    }

    private static GenerationRandom Stream() =>
        new GenerationSeed(0x2026_1221, 1, "rules", "catalog", "template").CreateStream("synthetic", 0, "joint");
}
