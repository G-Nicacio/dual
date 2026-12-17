using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RacialAscensionBudgetTests
{
    private static SheetState Hybrid(HybridStage? stage, int? spent = null) => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, stage, "RESERVED_ASCENSION_FIXTURE"),
        AscensionUsage = spent is { } rounds ? new(rounds) : null,
        CurrentHp = 23,
        CurrentEnergy = 17
    };

    [Fact]
    public void FiniteStagesUseCumulativeGlobalRoundsWithoutResourceChanges()
    {
        foreach (var (stage, maximum) in new[] { (HybridStage.Conflict, 3), (HybridStage.Coexistence, 6), (HybridStage.Acceptance, 10) })
        {
            var original = Hybrid(stage, 0);
            var sheet = original;
            for (var i = 0; i < maximum; i++)
            {
                Assert.Equal(new AscensionBudget(AscensionBudgetKind.Finite, maximum, maximum - i), AscensionBudgetRules.Describe(sheet));
                var next = AscensionBudgetRules.SpendCompletedGlobalRound(sheet);
                Assert.True(next.IsSuccess, next.Error);
                sheet = next.Value!;
                Assert.Equal(original, sheet with { AscensionUsage = original.AscensionUsage });
            }
            Assert.Equal(0, AscensionBudgetRules.Describe(sheet).RemainingRounds);
            Assert.Equal("ascension_budget_exhausted", AscensionBudgetRules.SpendCompletedGlobalRound(sheet).Error);
            Assert.Equal(0, original.AscensionUsage!.SpentRounds);
        }
    }

    [Fact]
    public void UnknownUsageIsNotAnUnusedBudgetAndManualOrUnlimitedAreNotFinite()
    {
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Finite, 3), AscensionBudgetRules.Describe(Hybrid(HybridStage.Conflict)));
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Manual), AscensionBudgetRules.Describe(Hybrid(HybridStage.Unawareness)));
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Unlimited), AscensionBudgetRules.Describe(Hybrid(HybridStage.Assimilation)));
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Unknown), AscensionBudgetRules.Describe(Hybrid(null)));
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Unknown), AscensionBudgetRules.Describe(SheetRules.Create()));
        foreach (var stage in Enum.GetValues<HybridStage>())
            Assert.Equal("ascension_budget_not_confirmed", AscensionBudgetRules.SpendCompletedGlobalRound(Hybrid(stage)).Error);
    }

    [Fact]
    public void OnlyApprovedShortOrLongRestRestoresKnownUsageAndNothingElse()
    {
        var sheet = Hybrid(HybridStage.Coexistence, 5);
        foreach (var eligibility in new[] { RestEligibility.Short, RestEligibility.Long })
        {
            var result = AscensionBudgetRules.RestoreApprovedRest(sheet, eligibility);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(sheet with { AscensionUsage = new(0) }, result.Value);
            Assert.Equal(result.Value, AscensionBudgetRules.RestoreApprovedRest(result.Value!, eligibility).Value);
        }
        foreach (var eligibility in new[] { RestEligibility.None, RestEligibility.Undecided })
            Assert.Equal(sheet, AscensionBudgetRules.RestoreApprovedRest(sheet, eligibility).Value);
        var unknown = Hybrid(HybridStage.Conflict);
        Assert.Equal(unknown, AscensionBudgetRules.RestoreApprovedRest(unknown, RestEligibility.Short).Value);
    }

    [Fact]
    public void InvalidUsageIsRejectedInsteadOfClampedOrTransferredToAnotherStage()
    {
        SheetState[] invalid = [Hybrid(HybridStage.Conflict, -1), Hybrid(HybridStage.Conflict, 4), Hybrid(HybridStage.Assimilation, 0), Hybrid(HybridStage.Unawareness, 0), Hybrid(null, 0), SheetRules.Create() with { AscensionUsage = new(0) }];
        foreach (var sheet in invalid)
        {
            Assert.Equal("invalid_ascension_usage", SheetRules.Validate(sheet).Error);
            Assert.False(AscensionBudgetRules.SpendCompletedGlobalRound(sheet).IsSuccess);
            Assert.False(AscensionBudgetRules.RestoreApprovedRest(sheet, RestEligibility.Short).IsSuccess);
        }
    }

    [Fact]
    public void UsageRoundTripsAndIsReservedWithoutChangingPublicProjection()
    {
        var original = Hybrid(HybridStage.Acceptance);
        var sheet = original with { AscensionUsage = new(4) };
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.True(SheetRules.Validate(restored).IsSuccess);
        Assert.Equal(sheet.AscensionUsage, restored.AscensionUsage);
        Assert.Equal(sheet.AscensionUsage, SheetRules.Project(restored, true).Private!.AscensionUsage);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
        Assert.DoesNotContain("AscensionUsage", JsonSerializer.Serialize(original));
    }
}
