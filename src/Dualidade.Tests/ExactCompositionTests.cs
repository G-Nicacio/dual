using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ExactCompositionTests
{
    [Fact]
    public void Qa01DoesNotSilentlyReplaceTheThreeDemons()
    {
        var domain = FiniteConditioning.Build(
            [FiniteConditioningTests.Race(), FiniteConditioningTests.Martial()], [FiniteConditioningTests.NoDemonMartial]);
        var result = ExactComposition.Solve(domain, 10, [new("race", "human", 7), new("race", "demon", 3)]);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, result.Status);
        Assert.Contains("race/demon", result.Diagnostic);
        Assert.Empty(result.Composition);
    }

    [Fact]
    public void FeasibleBatchSatisfiesEveryDimensionAndIsCanonical()
    {
        var domain = JointDomain();
        ExactQuota[] quotas = [new("race", "human", 7), new("race", "demon", 3),
            new("class", "martial", 4), new("class", "supernatural", 6)];
        var result = ExactComposition.Solve(domain, 10, quotas);
        var reverse = ExactComposition.Solve(JointDomain(reverse: true), 10, quotas.Reverse());

        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        Assert.Equal(FiniteSearchStatus.ValidDomain, reverse.Status);
        Assert.Equal(10, result.Composition.Count);
        Assert.All(quotas, quota =>
            Assert.Equal(quota.Count, result.Composition.Count(c => c.Choices[quota.AxisId] == quota.ChoiceId)));
        Assert.All(result.Composition, combination => Assert.Empty(combination.Exclusions));
        Assert.Equal(result.Composition.Select(Key), reverse.Composition.Select(Key));
        Assert.Equal(result.Attempts, reverse.Attempts);
    }

    [Fact]
    public void AConstrainedAxisCanOmitChoicesWithZeroQuota()
    {
        var result = ExactComposition.Solve(JointDomain(), 3, [new("race", "human", 3)]);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        Assert.Equal(3, result.Composition.Count);
        Assert.All(result.Composition, combination => Assert.Equal("human", combination.Choices["race"]));
    }

    [Fact]
    public void IndividuallyViableQuotasCanBeJointlyImpossible()
    {
        FiniteChoiceAxis[] axes = [Axis("first"), Axis("second"), Axis("third")];
        FiniteRestriction[] restrictions = [new("even-parity", choices => choices.Values.Count(value => value == "one") % 2 == 0)];
        var domain = FiniteConditioning.Build(axes, restrictions);
        var quotas = axes.SelectMany(axis => new[] { new ExactQuota(axis.Id, "zero", 1), new(axis.Id, "one", 1) }).ToArray();
        foreach (var axis in axes)
            Assert.Equal(FiniteSearchStatus.ValidDomain,
                ExactComposition.Solve(domain, 2, quotas.Where(quota => quota.AxisId == axis.Id)).Status);

        var result = ExactComposition.Solve(domain, 2, quotas);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, result.Status);
        Assert.True(result.Attempts > 0);
        Assert.Empty(result.Composition);
    }

    [Fact]
    public void MutuallyExclusiveRequiredChoicesAreInfeasible()
    {
        var domain = JointDomain();
        var result = ExactComposition.Solve(domain, 1, [new("race", "demon", 1), new("class", "martial", 1)]);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, result.Status);
        Assert.Empty(result.Composition);
    }

    [Fact]
    public void EmptyEffectiveDomainRetainsItsProvenStatus()
    {
        var domain = FiniteConditioning.Build([Axis("id")], [new("reject-everything", _ => false)]);
        var result = ExactComposition.Solve(domain, 1, [new("id", "one", 1)]);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, result.Status);
        Assert.Empty(result.Composition);
    }

    [Fact]
    public void InvalidQuotasHaveSeparateDiagnostics()
    {
        var domain = JointDomain();
        AssertInvalid([new("race", "human", 1)], "sum");
        AssertInvalid([new("race", "human", 3), new("race", "demon", -1)], "nonnegative");
        AssertInvalid([new("race", "unknown", 2)], "Unknown");
        AssertInvalid([new("unknown", "human", 2)], "Unknown");
        AssertInvalid([new("race", "human", 1), new("race", "human", 1)], "Duplicate");
        AssertInvalid([], "At least one");

        void AssertInvalid(ExactQuota[] quotas, string message)
        {
            var result = ExactComposition.Solve(domain, 2, quotas);
            Assert.Equal(FiniteSearchStatus.InvalidConfiguration, result.Status);
            Assert.Contains(message, result.Diagnostic);
        }
    }

    [Fact]
    public void BacktrackingRestoresBothAxesBeforeFindingTheWitness()
    {
        var domain = FiniteConditioning.Build([Axis("first"), Axis("second")],
            [new("not-zero-pair", choices => choices["first"] != "zero" || choices["second"] != "zero")]);
        var result = ExactComposition.Solve(domain, 2,
            [new("first", "one", 1), new("first", "zero", 1), new("second", "one", 1), new("second", "zero", 1)]);

        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        Assert.True(result.Attempts > 3);
        Assert.Collection(result.Composition, first =>
        {
            Assert.Equal("one", first.Choices["first"]);
            Assert.Equal("zero", first.Choices["second"]);
        }, second =>
        {
            Assert.Equal("zero", second.Choices["first"]);
            Assert.Equal("one", second.Choices["second"]);
        });
    }

    [Fact]
    public void SearchLimitNeverReportsMathematicalImpossibilityOrReturnsPartialBatch()
    {
        var domain = JointDomain();
        ExactQuota[] quotas = [new("race", "demon", 1), new("race", "human", 1),
            new("class", "martial", 1), new("class", "supernatural", 1)];
        var limited = ExactComposition.Solve(domain, 2, quotas, attemptLimit: 2);
        Assert.Equal(FiniteSearchStatus.ComputationalLimit, limited.Status);
        Assert.Equal(2, limited.Attempts);
        Assert.Empty(limited.Composition);
        Assert.Equal(FiniteSearchStatus.ValidDomain, ExactComposition.Solve(domain, 2, quotas).Status);
    }

    [Fact]
    public void CompositionOverAnIncompleteDomainIsInconclusive()
    {
        var domain = FiniteConditioning.Build([Axis("first"), Axis("second")], [], combinationLimit: 3);
        var result = ExactComposition.Solve(domain, 1, [new("first", "one", 1)]);
        Assert.Equal(FiniteSearchStatus.ComputationalLimit, domain.Status);
        Assert.Equal(FiniteSearchStatus.Inconclusive, result.Status);
        Assert.Contains("completed", result.Diagnostic);
        Assert.Empty(result.Composition);
    }

    private static string Key(FiniteCombination c) => $"{c.Choices["class"]}/{c.Choices["race"]}";

    private static FiniteChoiceAxis Axis(string id) => new(id, [new("zero", 1), new("one", 1)]);

    private static ConditionedDomain JointDomain(bool reverse = false)
    {
        FiniteChoiceAxis[] axes = [FiniteConditioningTests.Race(), FiniteConditioningTests.Class()];
        return FiniteConditioning.Build(reverse ? axes.Reverse() : axes, [FiniteConditioningTests.NoDemonMartial]);
    }
}
