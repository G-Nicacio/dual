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

    [Fact]
    public void ActiveWholeRoundEndsAtExhaustionWithoutChangingResources()
    {
        var sheet = Hybrid(HybridStage.Conflict, 1) with { ConventionalAscensionActive = true };
        Assert.True(SheetRules.Validate(sheet).IsSuccess);
        var next = AscensionBudgetRules.SpendActiveCompletedGlobalRound(sheet);
        Assert.True(next.IsSuccess, next.Error);
        Assert.Equal(sheet with { AscensionUsage = new(2) }, next.Value);
        var end = AscensionBudgetRules.SpendActiveCompletedGlobalRound(next.Value!);
        Assert.True(end.IsSuccess, end.Error);
        Assert.Equal(sheet with { AscensionUsage = new(3), ConventionalAscensionActive = false }, end.Value);
        Assert.True(SheetRules.Validate(end.Value!).IsSuccess);
        Assert.Equal("conventional_ascension_not_active", AscensionBudgetRules.SpendActiveCompletedGlobalRound(end.Value!).Error);
        Assert.Equal("conventional_ascension_not_active", AscensionBudgetRules.SpendCompletedGlobalRound(end.Value!).Error);
    }

    [Fact]
    public void ConfirmedTerminationKeepsSpentRoundsAndDoesNotInferUnknownForm()
    {
        var sheet = Hybrid(HybridStage.Acceptance, 4) with { ConventionalAscensionActive = true };
        var ended = AscensionBudgetRules.EndConventionalAscension(sheet);
        Assert.True(ended.IsSuccess, ended.Error);
        Assert.Equal(sheet with { ConventionalAscensionActive = false }, ended.Value);
        Assert.Equal(ended.Value, AscensionBudgetRules.EndConventionalAscension(ended.Value!).Value);
        Assert.Equal("conventional_ascension_not_confirmed", AscensionBudgetRules.EndConventionalAscension(Hybrid(HybridStage.Acceptance, 4)).Error);
        Assert.Equal("conventional_ascension_not_active", AscensionBudgetRules.SpendActiveCompletedGlobalRound(Hybrid(HybridStage.Acceptance, 4)).Error);
        Assert.Equal(sheet with { AscensionUsage = new(0) }, AscensionBudgetRules.RestoreApprovedRest(sheet, RestEligibility.Short).Value);
    }

    [Fact]
    public void InvalidActiveStateCannotInventBudgetOrApplyToOtherStages()
    {
        SheetState[] invalid =
        [
            Hybrid(HybridStage.Conflict), Hybrid(HybridStage.Conflict, 3),
            Hybrid(HybridStage.Assimilation), Hybrid(HybridStage.Unawareness), SheetRules.Create()
        ];
        foreach (var sheet in invalid)
        {
            var active = sheet with { ConventionalAscensionActive = true };
            Assert.Equal("invalid_conventional_ascension", SheetRules.Validate(active).Error);
            Assert.False(AscensionBudgetRules.SpendActiveCompletedGlobalRound(active).IsSuccess);
        }
    }

    [Fact]
    public void ConventionalFormStateIsReservedAndDoesNotBecomeLegacyEvidence()
    {
        var original = Hybrid(HybridStage.Coexistence, 2);
        var sheet = original with { ConventionalAscensionActive = true };
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.True(SheetRules.Validate(restored).IsSuccess);
        Assert.True(SheetRules.Project(restored, true).Private!.ConventionalAscensionActive);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
        Assert.DoesNotContain("ConventionalAscensionActive", JsonSerializer.Serialize(original));
        Assert.Null(JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(original))!.ConventionalAscensionActive);
    }

    [Fact]
    public void RecordedRoundChargesEvenAfterVoluntaryEndAndOnlyOnce()
    {
        var sheet = Hybrid(HybridStage.Conflict, 0) with { ConventionalAscensionActive = true };
        var marked = AscensionBudgetRules.RecordActiveRound(sheet, "encounter", 1);
        Assert.True(marked.IsSuccess, marked.Error);
        Assert.Equal(0, marked.Value!.AscensionUsage!.SpentRounds);
        Assert.Equal(marked.Value, AscensionBudgetRules.RecordActiveRound(marked.Value!, "encounter", 1).Value);
        var ended = AscensionBudgetRules.EndConventionalAscension(marked.Value!);
        Assert.True(ended.IsSuccess, ended.Error);
        var debited = AscensionBudgetRules.DebitRecordedRound(ended.Value!, "encounter", 1);
        Assert.True(debited.IsSuccess, debited.Error);
        Assert.Equal(ended.Value! with { AscensionUsage = new(1), AscensionRound = new("encounter", 1, true) }, debited.Value);
        Assert.Equal(debited.Value, AscensionBudgetRules.DebitRecordedRound(debited.Value!, "encounter", 1).Value);
        Assert.True(SheetRules.Validate(debited.Value!).IsSuccess);
    }

    [Fact]
    public void ThreeMarkedRoundsExhaustConflictAtBeginningOfFourthRound()
    {
        var sheet = Hybrid(HybridStage.Conflict, 0) with { ConventionalAscensionActive = true };
        for (var round = 1; round <= 3; round++)
        {
            var marked = AscensionBudgetRules.RecordActiveRound(sheet, "encounter", round);
            Assert.True(marked.IsSuccess, marked.Error);
            Assert.Equal(4 - round, AscensionBudgetRules.Describe(marked.Value!).RemainingRounds);
            Assert.Equal("ascension_round_requires_boundary", AscensionBudgetRules.SpendActiveCompletedGlobalRound(marked.Value!).Error);
            var debited = AscensionBudgetRules.DebitRecordedRound(marked.Value!, "encounter", round);
            Assert.True(debited.IsSuccess, debited.Error);
            sheet = debited.Value!;
            Assert.Equal(3 - round, AscensionBudgetRules.Describe(sheet).RemainingRounds);
            Assert.Equal(round < 3, sheet.ConventionalAscensionActive);
            Assert.True(SheetRules.Validate(sheet).IsSuccess);
        }
        Assert.Equal("conventional_ascension_not_active", AscensionBudgetRules.RecordActiveRound(sheet, "encounter", 4).Error);
    }

    [Fact]
    public void PendingRoundCannotBeReplacedOrChargedByAnotherBoundary()
    {
        var sheet = Hybrid(HybridStage.Acceptance, 2) with { ConventionalAscensionActive = true };
        Assert.Equal("ascension_round_not_recorded", AscensionBudgetRules.DebitRecordedRound(sheet, "encounter", 2).Error);
        var marked = AscensionBudgetRules.RecordActiveRound(sheet, "encounter", 2).Value!;
        Assert.Equal("ascension_round_out_of_order", AscensionBudgetRules.RecordActiveRound(marked, "encounter", 3).Error);
        Assert.Equal("ascension_round_out_of_order", AscensionBudgetRules.RecordActiveRound(marked, "other", 2).Error);
        Assert.Equal("ascension_round_not_recorded", AscensionBudgetRules.DebitRecordedRound(marked, "encounter", 3).Error);
        var debited = AscensionBudgetRules.DebitRecordedRound(marked, "encounter", 2).Value!;
        Assert.Equal("ascension_round_already_debited", AscensionBudgetRules.RecordActiveRound(debited, "encounter", 2).Error);
        Assert.Equal("ascension_round_out_of_order", AscensionBudgetRules.RecordActiveRound(debited, "encounter", 1).Error);
        Assert.Equal(2, marked.AscensionUsage!.SpentRounds);
    }

    [Fact]
    public void PendingRoundSurvivesSerializationWithoutPublicDisclosure()
    {
        var sheet = Hybrid(HybridStage.Coexistence, 2) with { ConventionalAscensionActive = true };
        var marked = AscensionBudgetRules.RecordActiveRound(sheet, "encounter", 1).Value!;
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(marked))!;
        Assert.True(SheetRules.Validate(restored).IsSuccess);
        Assert.Equal(marked.AscensionRound, SheetRules.Project(restored, true).Private!.AscensionRound);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(sheet, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
        Assert.DoesNotContain("AscensionRound", JsonSerializer.Serialize(sheet));
        Assert.Equal("invalid_ascension_round", SheetRules.Validate(marked with { AscensionRound = new("", 0) }).Error);
    }

    [Fact]
    public void PreparedActivationUsesStageActionWithoutSpendingResourcesOrRoundYet()
    {
        foreach (var (stage, cost) in new[]
        {
            (HybridStage.Conflict, AscensionActivationCost.Movement),
            (HybridStage.Coexistence, AscensionActivationCost.Movement),
            (HybridStage.Acceptance, AscensionActivationCost.Bonus)
        })
        {
            var sheet = Hybrid(stage, 1) with { ConventionalAscensionActive = false };
            var result = AscensionBudgetRules.PrepareActivation(sheet, "encounter", 2);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(cost, result.Value!.Cost);
            Assert.Equal(sheet with { ConventionalAscensionActive = true, AscensionRound = new("encounter", 2) }, result.Value.Sheet);
            Assert.True(SheetRules.Validate(result.Value.Sheet).IsSuccess);
        }
    }

    [Fact]
    public void ActivationRequiresKnownInactiveFiniteFormAndAvailableBudget()
    {
        foreach (var stage in new[] { HybridStage.Unawareness, HybridStage.Assimilation })
            Assert.Equal("ascension_budget_not_confirmed", AscensionBudgetRules.PrepareActivation(Hybrid(stage), "encounter", 1).Error);
        var unknown = Hybrid(HybridStage.Conflict, 0);
        Assert.Equal("conventional_ascension_not_confirmed_inactive", AscensionBudgetRules.PrepareActivation(unknown, "encounter", 1).Error);
        Assert.Equal("conventional_ascension_not_confirmed_inactive", AscensionBudgetRules.PrepareActivation(unknown with { ConventionalAscensionActive = true }, "encounter", 1).Error);
        Assert.Equal("ascension_budget_not_confirmed", AscensionBudgetRules.PrepareActivation(Hybrid(HybridStage.Conflict) with { ConventionalAscensionActive = false }, "encounter", 1).Error);
        var exhausted = Hybrid(HybridStage.Conflict, 3) with { ConventionalAscensionActive = false };
        Assert.Equal("ascension_budget_exhausted", AscensionBudgetRules.PrepareActivation(exhausted, "encounter", 1).Error);
    }

    [Fact]
    public void ReactivationInSameRoundPreservesSinglePendingDebit()
    {
        var sheet = Hybrid(HybridStage.Conflict, 0) with { ConventionalAscensionActive = false };
        var active = AscensionBudgetRules.PrepareActivation(sheet, "encounter", 1).Value!.Sheet;
        var ended = AscensionBudgetRules.EndConventionalAscension(active).Value!;
        var again = AscensionBudgetRules.PrepareActivation(ended, "encounter", 1);
        Assert.True(again.IsSuccess, again.Error);
        Assert.Equal(active, again.Value!.Sheet);
        var debited = AscensionBudgetRules.DebitRecordedRound(again.Value.Sheet, "encounter", 1).Value!;
        Assert.Equal(1, debited.AscensionUsage!.SpentRounds);
        Assert.Equal(debited, AscensionBudgetRules.DebitRecordedRound(debited, "encounter", 1).Value);
    }

    [Fact]
    public void ActivationCannotOverwritePendingOrAlreadyDebitedRound()
    {
        var sheet = Hybrid(HybridStage.Coexistence, 0) with { ConventionalAscensionActive = false };
        var active = AscensionBudgetRules.PrepareActivation(sheet, "encounter", 1).Value!.Sheet;
        var ended = AscensionBudgetRules.EndConventionalAscension(active).Value!;
        Assert.Equal("ascension_round_out_of_order", AscensionBudgetRules.PrepareActivation(ended, "encounter", 2).Error);
        Assert.Equal("ascension_round_out_of_order", AscensionBudgetRules.PrepareActivation(ended, "other", 1).Error);
        var debited = AscensionBudgetRules.DebitRecordedRound(ended, "encounter", 1).Value!;
        Assert.Equal("ascension_round_already_debited", AscensionBudgetRules.PrepareActivation(debited, "encounter", 1).Error);
        Assert.True(AscensionBudgetRules.PrepareActivation(debited, "encounter", 2).IsSuccess);
        Assert.Equal("invalid_ascension_round", AscensionBudgetRules.PrepareActivation(sheet, "", 0).Error);
    }

}
