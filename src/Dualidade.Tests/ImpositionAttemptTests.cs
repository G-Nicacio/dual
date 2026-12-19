using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ImpositionAttemptTests
{
    [Theory]
    [InlineData(0, 0, 2)]
    [InlineData(1, 5, 4)]
    [InlineData(2, 10, 8)]
    [InlineData(3, 20, 16)]
    [InlineData(4, 40, 32)]
    [InlineData(5, 80, 64)]
    [InlineData(6, 100, 128)]
    [InlineData(7, 100, 256)]
    public void ScheduleUsesAttemptNumberNotPreviousCount(int previous, int risk, int rounds)
    {
        var result = ImpositionAttemptRules.Quote(previous);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(new ImpositionAttemptTerms(previous + 1, risk, rounds), result.Value);
    }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 5, true)]
    [InlineData(1, 6, false)]
    [InlineData(5, 80, true)]
    [InlineData(5, 81, false)]
    [InlineData(6, 100, true)]
    public void InjuryPreventsOpeningAndStartsCooldownAtAttempt(int previous, int percentile, bool injured)
    {
        var result = ImpositionAttemptRules.Evaluate(previous, percentile);
        Assert.True(result.IsSuccess, result.Error);
        var decision = result.Value!;
        Assert.Equal(previous + 1, decision.Terms.Attempt);
        Assert.Equal(injured, decision.Injured);
        Assert.Equal(!injured, decision.Opens);
        Assert.Equal(injured, decision.ForfeitsTurn);
        Assert.Equal(injured, decision.CooldownStartsOnAttempt);
        Assert.Equal(ImpositionAttemptRules.Quote(previous).Value, decision.Terms);
    }

    [Fact]
    public void InvalidInputIsRejectedWithoutCappingOrOverflow()
    {
        Assert.Equal("imposition_counter_out_of_range", ImpositionAttemptRules.Quote(-1).Error);
        Assert.Equal("imposition_counter_out_of_range", ImpositionAttemptRules.Quote(int.MaxValue).Error);
        Assert.True(ImpositionAttemptRules.Quote(94).IsSuccess);
        Assert.Equal("imposition_counter_out_of_range", ImpositionAttemptRules.Quote(95).Error);
        Assert.Equal("invalid_imposition_percentile", ImpositionAttemptRules.Evaluate(0, 0).Error);
        Assert.Equal("invalid_imposition_percentile", ImpositionAttemptRules.Evaluate(0, 101).Error);
    }
}
