using Dualidade.Domain;

namespace Dualidade.Rules;

public enum MasteryLearningUnit
{
    PercentagePoints,
    RawExperience
}

public sealed record MasteryLearningNormalized(decimal PercentagePoints, decimal? Reference);
public sealed record MasteryLearningFactors(decimal RankFactor, decimal IntelligenceFactor, decimal AptitudeFactor);
public sealed record MasteryLearningRankQuote(MasteryLearningNormalized Basis, MasteryLearningFactors Factors,
    MasteryLearningComponentsQuote Components, decimal TalentFraction, decimal TransferFactor, decimal UnroundedPercentagePoints);

// Pure synthetic quotes for the current rank only. No authentication, storage, grant or cross-rank repricing.
public static class MasteryLearningApprovedMath
{
    public static Result<MasteryLearningNormalized> Normalize(decimal amount, MasteryLearningUnit unit, int? level = null)
    {
        if (amount < 0 || !Enum.IsDefined(unit) || level is < 1 or > 10)
            return Result<MasteryLearningNormalized>.Fail("invalid_mastery_learning_basis");
        if (unit == MasteryLearningUnit.PercentagePoints)
            return Result<MasteryLearningNormalized>.Success(new(amount, null));
        if (level is not int n)
            return Result<MasteryLearningNormalized>.Fail("mastery_learning_level_required");
        var reference = 1000m * (1 << (n - 1));
        // R is divisible by 100; dividing directly avoids overflowing amount * 100.
        return Result<MasteryLearningNormalized>.Success(new(amount / (reference / 100m), reference));
    }

    public static Result<MasteryLearningFactors> Factors(int currentRank, decimal baseIntelligence, MasteryLearningAptitude? aptitude)
    {
        if (currentRank is < 0 or > 5 || baseIntelligence < 0 || aptitude is not MasteryLearningAptitude a || !Enum.IsDefined(a))
            return Result<MasteryLearningFactors>.Fail("invalid_mastery_learning_factors");
        if (currentRank == 5)
            return Result<MasteryLearningFactors>.Fail("mastery_learning_at_max");
        var rank = currentRank switch { 0 => 3m, 1 => 2m, 2 => 1m, 3 => .75m, _ => .5m };
        var natural = a switch
        {
            MasteryLearningAptitude.Low => .5m,
            MasteryLearningAptitude.Conventional => 1m,
            MasteryLearningAptitude.Talented => 1.5m,
            MasteryLearningAptitude.Prodigy => 2m,
            _ => 3m
        };
        // Approximate irrational root for a diagnostic quote, not a persistence rounding policy.
        var intelligence = (decimal)Math.Sqrt(Math.Sqrt((double)baseIntelligence / 10d));
        return Result<MasteryLearningFactors>.Success(new(rank, intelligence, natural));
    }

    public static Result<MasteryLearningRankQuote> QuoteCurrentRank(CampaignState state, SheetState sheet, MasteryLearningInput input,
        MasteryLearningUnit unit, int? level, decimal baseIntelligence, MasteryLearningAptitude? aptitude)
    {
        if (input.Origin is not (MasteryLearningOrigin.Natural or MasteryLearningOrigin.NaturalFormalTraining))
            return Result<MasteryLearningRankQuote>.Fail("mastery_learning_classified_basis_required");
        var basis = Normalize(input.Amount, unit, level);
        if (!basis.IsSuccess)
            return Result<MasteryLearningRankQuote>.Fail(basis.Error!);
        var factors = Factors(input.CurrentRank, baseIntelligence, aptitude);
        if (!factors.IsSuccess)
            return Result<MasteryLearningRankQuote>.Fail(factors.Error!);
        var components = MasteryLearningComponents.Quote(state, sheet, input with { Amount = basis.Value!.PercentagePoints });
        if (!components.IsSuccess)
            return Result<MasteryLearningRankQuote>.Fail(components.Error!);
        var c = components.Value!;
        if (c.Transfer?.TotalFraction is not decimal transfer)
            return Result<MasteryLearningRankQuote>.Fail("mastery_learning_relationships_unknown");
        var f = factors.Value!;
        var talent = (c.MT01?.Fraction ?? 0) + (c.MT02?.Fraction ?? 0) + (c.MT04?.Fraction ?? 0) + (c.MT05?.Fraction ?? 0);
        try
        {
            var result = basis.Value!.PercentagePoints * f.RankFactor * f.IntelligenceFactor * f.AptitudeFactor * (1 + transfer) * (1 + talent);
            return Result<MasteryLearningRankQuote>.Success(new(basis.Value!, f, c, talent, 1 + transfer, result));
        }
        catch (OverflowException)
        {
            return Result<MasteryLearningRankQuote>.Fail("mastery_learning_decimal_overflow");
        }
    }
}

// Percentage-only value object. It has no purchased points or archived XP, so the arithmetic cannot touch either.
public sealed record MasteryLearningPercentageProgress(int Rank, decimal PercentagePoints);
public sealed record MasteryLearningAdvance(MasteryLearningPercentageProgress Progress, int LearnedRanks, decimal AcceptedPercentagePoints,
    decimal UnusedAtMax)
{
    public bool IsMax => Progress.Rank == 5;
}

public static class MasteryLearningPercentageAdvance
{
    private static bool IsQuantized(decimal value) => decimal.Round(value, 2) == value;

    public static bool IsValid(MasteryLearningPercentageProgress progress) => progress.Rank is >= 0 and <= 5
        && progress.PercentagePoints is >= 0 and < 100 && (progress.Rank < 5 || progress.PercentagePoints == 0)
        && IsQuantized(progress.PercentagePoints);

    // Only an already-final, exactly representable percentage award may enter here. Never pass a base quote implicitly.
    public static Result<MasteryLearningAdvance> ApplyFinal(MasteryLearningPercentageProgress progress, decimal finalPercentagePoints)
    {
        if (!IsValid(progress) || finalPercentagePoints < 0 || !IsQuantized(finalPercentagePoints))
            return Result<MasteryLearningAdvance>.Fail("invalid_mastery_learning_percentage_progress");
        var capacity = (5 - progress.Rank) * 100m - progress.PercentagePoints;
        var accepted = Math.Min(capacity, finalPercentagePoints);
        var total = progress.PercentagePoints + accepted;
        var gained = (int)(total / 100m);
        var next = new MasteryLearningPercentageProgress(progress.Rank + gained, total % 100m);
        return Result<MasteryLearningAdvance>.Success(new(next, gained, accepted, finalPercentagePoints - accepted));
    }
}
