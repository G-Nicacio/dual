using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryLearningRepricingTests
{
    private static CampaignState Fixture(bool talents)
    {
        var actor = Guid.NewGuid();
        var definitions = ReviewedMasteryLearning.Definitions();
        var sheet = SheetRules.Create() with
        {
            Level = 6,
            Talents = talents ? definitions.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray() : [],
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

    private static MasteryLearningInput Input(int rank, decimal amount) => new("short-blades", rank, amount, MasteryLearningOrigin.Natural, []);

    private static Result<MasteryLearningRepricedAdvance> Quote(CampaignState state, MasteryLearningPercentageProgress progress,
        MasteryLearningInput input, MasteryLearningUnit unit = MasteryLearningUnit.PercentagePoints, decimal intelligence = 10,
        MasteryLearningAptitude? aptitude = MasteryLearningAptitude.Conventional) =>
        MasteryLearningRepricing.Quote(state, state.Characters.Single().Sheet!, progress, input, unit, 6, intelligence, aptitude);

    [Fact]
    public void ApprovedExampleRepricesRemainingBaseAndRawMatchesDirect()
    {
        var state = Fixture(false);
        var before = JsonSerializer.Serialize(state);
        var q = Quote(state, new(0, 90), Input(0, 10)).Value!;
        Assert.Equal(new MasteryLearningRepricedAdvance(new(1, 13.33m), 1, false), q);
        Assert.Equal(q, Quote(state, new(0, 90), Input(0, 3200), MasteryLearningUnit.RawExperience).Value);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData(0, 70, 10, 1, 0)]
    [InlineData(0, 70, 60, 2, 0)]
    [InlineData(0, 70, 80, 2, 20)]
    [InlineData(2, 90, 30, 3, 15)]
    [InlineData(3, 85, 30, 4, 5)]
    [InlineData(4, 90, 20, 5, 0)]
    [InlineData(1, 25, 0, 1, 25)]
    public void ExactAndMultipleBoundaries(int rank, int progress, int amount, int next, int expected)
    {
        var q = Quote(Fixture(false), new(rank, progress), Input(rank, amount)).Value!;
        Assert.Equal(new MasteryLearningRepricedAdvance(new(next, expected), next - rank, false), q);
    }

    [Fact]
    public void PolymathStopsAtTrainedAndAllOtherFactorsRemain()
    {
        var state = Fixture(true);
        // Natural rank 1: 2 * 1.55 = 3.10. Ten pp cost 100/31 base.
        // Rank 2: 1 * 1.30. Remaining 210/31 base gives 273/31 = 8.80645... pp.
        var q = Quote(state, new(1, 90), Input(1, 10)).Value!;
        Assert.Equal(new MasteryLearningRepricedAdvance(new(2, 8.81m), 1, false), q);
        var revoked = state with { TalentExecutorAuthorizations = [] };
        Assert.Equal(new MasteryLearningRepricedAdvance(new(2, 5), 1, false), Quote(revoked, new(1, 90), Input(1, 10)).Value);
    }

    [Fact]
    public void FormalTrainingAndTransferStaySeparateDuringRepricing()
    {
        var state = Fixture(true);
        var input = Input(1, 10) with { Origin = MasteryLearningOrigin.NaturalFormalTraining, Related = [new("other", 5), new("third", 3)] };
        // Rank 1 rate 5.616; rank 2 rate 2.418. No crossing in the first control.
        Assert.Equal(new MasteryLearningPercentageProgress(1, 56.16m), Quote(state, new(1, 0), input).Value!.Progress);
        Assert.Equal(new MasteryLearningPercentageProgress(2, 19.87m), Quote(state, new(1, 90), input).Value!.Progress);
    }

    [Theory]
    [InlineData("0.0049", "0")]
    [InlineData("0.0051", "0.01")]
    [InlineData("1.2349", "1.23")]
    [InlineData("1.2351", "1.24")]
    public void FinalNearestCentWithoutIntermediateQuantization(string amount, string expected)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var q = Quote(Fixture(false), new(2, 0), Input(2, decimal.Parse(amount, culture))).Value!;
        Assert.Equal(decimal.Parse(expected, culture), q.Progress.PercentagePoints);
    }

    [Theory]
    [InlineData("0.005", 2, "0.01")]
    [InlineData("1.235", 2, "1.24")]
    [InlineData("99.995", 3, "0")]
    public void ExactMidpointRoundsUpAtFinalCent(string amount, int expectedRank, string expectedProgress)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var value = decimal.Parse(amount, culture);
        var expected = decimal.Parse(expectedProgress, culture);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(expectedRank, expected), expectedRank - 2, false),
            Quote(Fixture(false), new(2, 0), Input(2, value)).Value);
    }

    [Fact]
    public void ExactMidpointAfterRepricingAndAtMaxRoundsUpWithoutPhantomBase()
    {
        var state = Fixture(false);
        // 1 base completes Leigo at 97%; remaining 0.0025 * 2 = 0.005 pp.
        Assert.Equal(new MasteryLearningRepricedAdvance(new(1, .01m), 1, false),
            Quote(state, new(0, 97), Input(0, 1.0025m)).Value);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 1, false),
            Quote(state, new(4, 99.99m), Input(4, .01m)).Value);
    }

    [Fact]
    public void RoundingToHundredAdvancesWithoutRepricingNonexistentBase()
    {
        Assert.Equal(new MasteryLearningRepricedAdvance(new(3, 0), 1, false), Quote(Fixture(false), new(2, 99.99m), Input(2, .006m)).Value);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 1, false), Quote(Fixture(false), new(4, 99.99m), Input(4, .012m)).Value);
    }

    [Fact]
    public void MaxAndLargeAwardsAreBoundedWithoutDecimalOverflow()
    {
        var state = Fixture(false);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 5, true), Quote(state, new(0, 0), Input(0, decimal.MaxValue)).Value);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 0, true), Quote(state, new(5, 0), Input(5, 10)).Value);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 0, false), Quote(state, new(5, 0), Input(5, 0)).Value);
    }

    [Fact]
    public void ZeroIntelligenceDoesNotConsumeBaseOrLoop()
    {
        Assert.Equal(new MasteryLearningRepricedAdvance(new(1, 25), 0, false), Quote(Fixture(false), new(1, 25), Input(1, 100), intelligence: 0).Value);
    }

    [Fact]
    public void InvalidAndUnclassifiedInputsFailWithoutChangingState()
    {
        var state = Fixture(false);
        var before = JsonSerializer.Serialize(state);
        Assert.False(Quote(state, new(1, 0), Input(0, 1)).IsSuccess);
        Assert.False(Quote(state, new(1, .001m), Input(1, 1)).IsSuccess);
        Assert.False(Quote(state, new(1, 0), Input(1, -1)).IsSuccess);
        Assert.False(Quote(state, new(1, 0), Input(1, 1), aptitude: null).IsSuccess);
        Assert.False(Quote(state, new(1, 0), Input(1, 1) with { Related = null }).IsSuccess);
        Assert.False(Quote(state, new(1, 0), Input(1, 1) with { Related = [new("short-blades", 2)] }).IsSuccess);
        Assert.False(Quote(state, new(1, 0), Input(1, 1) with { Origin = MasteryLearningOrigin.FinalAward }).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ExactIrrationalFourthRootRoundsImmediatelyBelowMidpointDown()
    {
        var q = Quote(Fixture(false), new(4, 0), Input(4, 2.077014145676674921286879926m), intelligence: 20).Value!;
        Assert.Equal(new MasteryLearningPercentageProgress(4, 1.23m), q.Progress);
    }

    [Fact]
    public void ExactIrrationalFourthRootRoundsImmediatelyAboveMidpointUp()
    {
        // The exact value is about 4.18e-28 pp above 1.235; the inherited double root is below it.
        var q = Quote(Fixture(false), new(4, 0), Input(4, 2.077014145676674921286879927m), intelligence: 20).Value!;
        Assert.Equal(new MasteryLearningPercentageProgress(4, 1.24m), q.Progress);
    }

    [Fact]
    public void ExactRationalFourthRootRoundsExactMidpointUp()
    {
        // INT 160 gives fourthRoot(16) = 2 exactly; rank-4 factor 0.5 leaves an exact 1.235 midpoint.
        var result = Quote(Fixture(false), new(4, 0), Input(4, 1.235m), intelligence: 160);
        Assert.Equal(new MasteryLearningPercentageProgress(4, 1.24m), result.Value!.Progress);
    }

    [Fact]
    public void ExactIrrationalFourthRootDistinguishesUnusedBaseAtMax()
    {
        var state = Fixture(false);
        var below = Quote(state, new(4, 99.99m), Input(4, 0.016817928305074290860622509m), intelligence: 20).Value!;
        var above = Quote(state, new(4, 99.99m), Input(4, 0.01681792830507429086062251m), intelligence: 20).Value!;

        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 1, false), below);
        Assert.Equal(new MasteryLearningRepricedAdvance(new(5, 0), 1, true), above);
    }

    [Fact]
    public void ExactIrrationalFourthRootPreservesRawAndDirectEquivalence()
    {
        var state = Fixture(false);
        var sheet = state.Characters.Single().Sheet!;
        var progress = new MasteryLearningPercentageProgress(4, 0);
        var direct = Quote(state, progress, Input(4, 2.077014145676674921286879927m), intelligence: 20).Value!;
        var raw = MasteryLearningRepricing.Quote(state, sheet, progress,
            Input(4, 20.770141456766749212868799270m), MasteryLearningUnit.RawExperience, 1, 20,
            MasteryLearningAptitude.Conventional).Value!;

        Assert.Equal(direct, raw);
        Assert.Equal(new MasteryLearningPercentageProgress(4, 1.24m), raw.Progress);
    }

}
