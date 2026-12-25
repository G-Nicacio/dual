using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryLearningApprovedMathTests
{
    [Theory]
    [InlineData(1, 1000)]
    [InlineData(6, 32000)]
    [InlineData(10, 512000)]
    public void RawExperienceUsesReferenceButDirectPercentDoesNot(int level, int reference)
    {
        var raw = MasteryLearningApprovedMath.Normalize(reference / 10m, MasteryLearningUnit.RawExperience, level);
        Assert.Equal(new MasteryLearningNormalized(10, reference), raw.Value);
        Assert.Equal(new MasteryLearningNormalized(10, null), MasteryLearningApprovedMath.Normalize(10, MasteryLearningUnit.PercentagePoints, level).Value);
    }

    [Fact]
    public void NormalizationPreservesFractionAndHandlesLargeRawWithoutIntermediateOverflow()
    {
        Assert.Equal(.01953125m, MasteryLearningApprovedMath.Normalize(100, MasteryLearningUnit.RawExperience, 10).Value!.PercentagePoints);
        Assert.Equal(2.345m, MasteryLearningApprovedMath.Normalize(2.345m, MasteryLearningUnit.PercentagePoints).Value!.PercentagePoints);
        Assert.Equal(decimal.MaxValue / 10m, MasteryLearningApprovedMath.Normalize(decimal.MaxValue, MasteryLearningUnit.RawExperience, 1).Value!.PercentagePoints);
    }

    [Fact]
    public void InvalidNormalizationFailsWithoutInferringUnitOrLevel()
    {
        Assert.Equal("mastery_learning_level_required", MasteryLearningApprovedMath.Normalize(10, MasteryLearningUnit.RawExperience).Error);
        Assert.False(MasteryLearningApprovedMath.Normalize(-1, MasteryLearningUnit.PercentagePoints).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Normalize(1, (MasteryLearningUnit)99).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Normalize(1, MasteryLearningUnit.RawExperience, 0).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Normalize(1, MasteryLearningUnit.RawExperience, 11).IsSuccess);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, .75)]
    [InlineData(4, .5)]
    public void NextRankFactors(int rank, double expected)
    {
        Assert.Equal(new MasteryLearningFactors((decimal)expected, 2, 1), MasteryLearningApprovedMath.Factors(rank, 160, MasteryLearningAptitude.Conventional).Value);
    }

    [Theory]
    [InlineData(MasteryLearningAptitude.Low, .5)]
    [InlineData(MasteryLearningAptitude.Conventional, 1)]
    [InlineData(MasteryLearningAptitude.Talented, 1.5)]
    [InlineData(MasteryLearningAptitude.Prodigy, 2)]
    [InlineData(MasteryLearningAptitude.Genius, 3)]
    public void ExactAptitudeScale(MasteryLearningAptitude aptitude, double expected)
    {
        Assert.Equal(new MasteryLearningFactors(1, 1, (decimal)expected), MasteryLearningApprovedMath.Factors(2, 10, aptitude).Value);
    }

    [Fact]
    public void FactorsDoNotDefaultMissingAptitudeOrInventNextRankAtMax()
    {
        Assert.False(MasteryLearningApprovedMath.Factors(1, 10, null).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Factors(1, 10, (MasteryLearningAptitude)99).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Factors(1, -1, MasteryLearningAptitude.Conventional).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Factors(-1, 10, MasteryLearningAptitude.Conventional).IsSuccess);
        Assert.False(MasteryLearningApprovedMath.Factors(6, 10, MasteryLearningAptitude.Conventional).IsSuccess);
        Assert.Equal("mastery_learning_at_max", MasteryLearningApprovedMath.Factors(5, 10, MasteryLearningAptitude.Conventional).Error);
        Assert.InRange(MasteryLearningApprovedMath.Factors(1, 100, MasteryLearningAptitude.Conventional).Value!.IntelligenceFactor, 1.7782794100389m, 1.7782794100390m);
    }

    private static CampaignState Fixture()
    {
        var actor = Guid.NewGuid();
        var definitions = ReviewedMasteryLearning.Definitions();
        var sheet = SheetRules.Create() with
        {
            Level = 6,
            Talents = definitions.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray(),
            Masteries = [new("short-blades", 1, 19, 1)]
        };
        return new CampaignState(Guid.NewGuid(), "Laboratory", 0, [], [new(actor, "Fixture", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new()) with
        {
            TalentCatalog = definitions,
            TalentRevisionHistory = [],
            TalentExecutorAuthorizations = definitions.Select(d => new TalentExecutorAuthorization(new(d.Id, d.Version),
                TalentExecutorRules.Fingerprint(d), actor, "Synthetic laboratory evidence")).ToArray()
        };
    }

    private static MasteryLearningInput Input() => new("short-blades", 1, 10, MasteryLearningOrigin.NaturalFormalTraining, [new("other", 5), new("third", 3)]);
    private static Result<MasteryLearningRankQuote> Quote(CampaignState state, MasteryLearningInput input, MasteryLearningUnit unit = MasteryLearningUnit.PercentagePoints) =>
        MasteryLearningApprovedMath.QuoteCurrentRank(state, state.Characters.Single().Sheet!, input, unit, 6, 10, MasteryLearningAptitude.Conventional);

    [Fact]
    public void RankQuoteGroupsMTAdditivelyAndTransferSeparatelyWithoutMutatingState()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var q = Quote(state, Input()).Value!;
        Assert.Equal(.80m, q.TalentFraction);
        Assert.Equal(1.56m, q.TransferFactor);
        Assert.Equal(56.16m, q.UnroundedPercentagePoints);
        Assert.Equal(q.UnroundedPercentagePoints, Quote(state, Input() with { Amount = 3200 }, MasteryLearningUnit.RawExperience).Value!.UnroundedPercentagePoints);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void QuoteRecomputesAuthorityAndDoesNotInferRelations()
    {
        var state = Fixture();
        var revoked = state with { TalentExecutorAuthorizations = [] };
        var q = Quote(revoked, Input()).Value!;
        Assert.Equal(0m, q.TalentFraction);
        Assert.Equal(1.4m, q.TransferFactor);
        Assert.Equal(28m, q.UnroundedPercentagePoints);
        Assert.Equal("mastery_learning_relationships_unknown", Quote(state, Input() with { Related = null }).Error);
        Assert.Equal(36m, Quote(state, Input() with { Related = [] }).Value!.UnroundedPercentagePoints);
    }

    [Theory]
    [InlineData(MasteryLearningOrigin.FinalAward)]
    [InlineData(MasteryLearningOrigin.Unclassified)]
    public void FinalAndUnclassifiedAwardsCannotBeRecomputed(MasteryLearningOrigin origin)
    {
        Assert.Equal("mastery_learning_classified_basis_required", Quote(Fixture(), Input() with { Origin = origin, Related = null }).Error);
    }

    [Fact]
    public void RankQuoteFailsClosedOnOverflow()
    {
        Assert.Equal("mastery_learning_decimal_overflow", Quote(Fixture(), Input() with { Amount = decimal.MaxValue, Related = [] }).Error);
    }

    [Theory]
    [InlineData(1, 85, 40, 2, 25, 1)]
    [InlineData(0, 99.99, .01, 1, 0, 1)]
    [InlineData(0, 10, 250, 2, 60, 2)]
    [InlineData(3, 10, 0, 3, 10, 0)]
    public void AlreadyFinalPercentageCarriesAcrossRanks(int rank, double progress, double award, int expectedRank, double expectedProgress, int gained)
    {
        var q = MasteryLearningPercentageAdvance.ApplyFinal(new(rank, (decimal)progress), (decimal)award).Value!;
        Assert.Equal(new MasteryLearningPercentageProgress(expectedRank, (decimal)expectedProgress), q.Progress);
        Assert.Equal(gained, q.LearnedRanks);
        Assert.Equal((decimal)award, q.AcceptedPercentagePoints);
        Assert.Equal(0m, q.UnusedAtMax);
        Assert.False(q.IsMax);
    }

    [Fact]
    public void MaxStopsAccumulationWithoutOverflowOrFurtherRanks()
    {
        var q = MasteryLearningPercentageAdvance.ApplyFinal(new(4, 99.99m), decimal.MaxValue).Value!;
        Assert.True(q.IsMax);
        Assert.Equal(new MasteryLearningPercentageProgress(5, 0), q.Progress);
        Assert.Equal(1, q.LearnedRanks);
        Assert.Equal(.01m, q.AcceptedPercentagePoints);
        var max = MasteryLearningPercentageAdvance.ApplyFinal(q.Progress, 10).Value!;
        Assert.Equal(new MasteryLearningAdvance(q.Progress, 0, 0, 10), max);
        Assert.Equal(9.99m, MasteryLearningPercentageAdvance.ApplyFinal(new(4, 99.99m), 10).Value!.UnusedAtMax);
    }

    [Fact]
    public void AdvancementRejectsUnquantizedInputsRatherThanChoosingRoundingOrLegacyConversion()
    {
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(1, 0), .001m).IsSuccess);
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(1, .001m), 1).IsSuccess);
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(1, 100), 0).IsSuccess);
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(5, 1), 0).IsSuccess);
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(6, 0), 0).IsSuccess);
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(1, 0), -1).IsSuccess);
        Assert.False(MasteryLearningPercentageAdvance.ApplyFinal(new(1, -1), 1).IsSuccess);
    }
}
