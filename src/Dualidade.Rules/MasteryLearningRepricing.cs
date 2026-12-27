using System.Numerics;
using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record MasteryLearningRepricedAdvance(MasteryLearningPercentageProgress Progress, int LearnedRanks,
    bool UnusedBaseAtMax)
{
    public bool IsMax => Progress.Rank == 5;
}

// Synthetic quote only. No state mutation, legacy conversion, relation discovery or operational authorization.
public static class MasteryLearningRepricing
{
    public static Result<MasteryLearningRepricedAdvance> Quote(CampaignState state, SheetState sheet,
        MasteryLearningPercentageProgress progress, MasteryLearningInput input, MasteryLearningUnit unit,
        int? level, decimal baseIntelligence, MasteryLearningAptitude? aptitude, LearningContext? kept = null)
    {
        if (!MasteryLearningPercentageAdvance.ApplyFinal(progress, 0).IsSuccess || input.CurrentRank != progress.Rank)
            return Fail("invalid_mastery_learning_percentage_progress");
        if (input.Origin is not (MasteryLearningOrigin.Natural or MasteryLearningOrigin.NaturalFormalTraining))
            return Fail("mastery_learning_classified_basis_required");
        var normalized = MasteryLearningApprovedMath.Normalize(input.Amount, unit, level);
        if (!normalized.IsSuccess)
            return Fail(normalized.Error!);

        // Preserve the original input as an exact rational base, including raw-XP normalization.
        var remaining = Ratio.FromDecimal(input.Amount);
        if (normalized.Value!.Reference is decimal reference)
            remaining /= Ratio.FromDecimal(reference / 100m);

        var rank = progress.Rank;
        if (rank == 5)
            return Success(rank, 0, progress.Rank, !remaining.IsZero);

        // q is the exact algebraic value fourthRoot(INT / 10), not a floating-point approximation.
        var intelligenceRadicand = Ratio.FromDecimal(baseIntelligence) / Ratio.FromDecimal(10m);
        var consumedCoefficient = Ratio.Zero;
        var current = Ratio.FromDecimal(progress.PercentagePoints);
        var currentDecimal = progress.PercentagePoints;
        var hundred = Ratio.FromDecimal(100m);
        var zero = Ratio.Zero;
        var rankCoefficient = Ratio.Zero;

        while (rank < 5)
        {
            // Factors validates the approved rank/INT/aptitude inputs. Its approximate root field is deliberately unused.
            var factors = MasteryLearningApprovedMath.Factors(rank, baseIntelligence, aptitude);
            if (!factors.IsSuccess)
                return Fail(factors.Error!);
            var approvedFactors = factors.Value!;

            // A kept context replaces today's sheet: the award belongs to the moment it was earned.
            // Re-evaluate the existing synthetic MT authority and MT05 applicability for every rank.
            var components = MasteryLearningComponents.Quote(state, sheet,
                input with { CurrentRank = rank, Amount = 1m });
            if (!components.IsSuccess)
                return Fail(components.Error!);
            var componentQuote = components.Value!;
            if ((kept?.Transfer ?? componentQuote.Transfer?.TotalFraction) is not decimal transfer)
                return Fail("mastery_learning_relationships_unknown");

            decimal talent;
            try
            {
                talent = kept is not null ? kept.Natural + (rank <= 1 ? kept.Novice : 0m) : (componentQuote.MT01?.Fraction ?? 0m) + (componentQuote.MT02?.Fraction ?? 0m) +
                    (componentQuote.MT04?.Fraction ?? 0m) + (componentQuote.MT05?.Fraction ?? 0m);
                rankCoefficient = Ratio.FromDecimal(approvedFactors.RankFactor) *
                    Ratio.FromDecimal(approvedFactors.AptitudeFactor) * Ratio.FromDecimal(1m + transfer) *
                    Ratio.FromDecimal(1m + talent);
            }
            catch (OverflowException)
            {
                return Fail("mastery_learning_decimal_overflow");
            }

            if (remaining.IsZero || intelligenceRadicand.IsZero || rankCoefficient.IsZero)
                break;

            // A rank consumes (100 - current) / coefficient of the original base, divided by q.
            // Compare remaining * q against that rational amount without approximating q.
            var requiredCoefficient = consumedCoefficient + (hundred - current) / rankCoefficient;
            if (CompareProductWithFourthRoot(remaining, intelligenceRadicand, requiredCoefficient) < 0)
                break;

            consumedCoefficient = requiredCoefficient;
            rank++;
            current = zero;
            currentDecimal = 0m;
        }

        if (rank == 5)
        {
            var unused = !intelligenceRadicand.IsZero &&
                CompareProductWithFourthRoot(remaining, intelligenceRadicand, consumedCoefficient) > 0;
            return Success(rank, 0, progress.Rank, unused);
        }

        if (remaining.IsZero || intelligenceRadicand.IsZero || rankCoefficient.IsZero)
            return Success(rank, currentDecimal, progress.Rank, false);

        // Find the exact floor cent by integer binary search; no intermediate progress rounding occurs.
        var low = checked((int)(currentDecimal * 100m));
        var high = 10000;
        while (low < high)
        {
            var middle = low + (high - low + 1) / 2;
            var target = Ratio.FromFraction(middle, 100);
            if (CompareProgressToTarget(remaining, intelligenceRadicand, consumedCoefficient, current,
                    rankCoefficient, target) >= 0)
                low = middle;
            else
                high = middle - 1;
        }

        // Author-approved ML-P08: nonnegative exact midpoints round upward, only at the final cent.
        var midpoint = Ratio.FromFraction((2 * low) + 1, 200);
        var midpointComparison = CompareProgressToTarget(remaining, intelligenceRadicand, consumedCoefficient,
            current, rankCoefficient, midpoint);
        var roundedCents = low + (midpointComparison >= 0 ? 1 : 0);
        if (roundedCents == 10000)
            return Success(rank + 1, 0, progress.Rank, false);
        return Success(rank, roundedCents / 100m, progress.Rank, false);
    }

    private static int CompareProgressToTarget(Ratio baseAmount, Ratio intelligenceRadicand, Ratio consumedCoefficient,
        Ratio currentProgress, Ratio rankCoefficient, Ratio target)
    {
        if (target.CompareTo(currentProgress) <= 0)
            return 1;
        var requiredCoefficient = consumedCoefficient + (target - currentProgress) / rankCoefficient;
        return CompareProductWithFourthRoot(baseAmount, intelligenceRadicand, requiredCoefficient);
    }

    // For nonnegative rationals a, b and r, compare a * fourthRoot(r) with b by comparing a^4 * r with b^4.
    // This is exact even when fourthRoot(r) is irrational and does not choose a midpoint policy.
    private static int CompareProductWithFourthRoot(Ratio amount, Ratio radicand, Ratio threshold)
    {
        if (amount.Numerator.Sign < 0 || radicand.Numerator.Sign < 0 || threshold.Numerator.Sign < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Fourth-root comparison requires nonnegative values.");
        return (amount.Pow(4) * radicand).CompareTo(threshold.Pow(4));
    }

    private static Result<MasteryLearningRepricedAdvance> Success(int rank, decimal progress, int initialRank, bool unused) =>
        Result<MasteryLearningRepricedAdvance>.Success(new(new(rank, progress), rank - initialRank, unused));

    private static Result<MasteryLearningRepricedAdvance> Fail(string error) => Result<MasteryLearningRepricedAdvance>.Fail(error);

    private readonly record struct Ratio
    {
        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }
        public bool IsZero => Numerator.IsZero;
        public static Ratio Zero => new(BigInteger.Zero, BigInteger.One);

        private Ratio(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
                throw new DivideByZeroException();
            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }
            var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
            Numerator = numerator / gcd;
            Denominator = denominator / gcd;
        }

        public static Ratio FromDecimal(decimal value)
        {
            var bits = decimal.GetBits(value);
            var numerator = (BigInteger)(uint)bits[0] + ((BigInteger)(uint)bits[1] << 32) + ((BigInteger)(uint)bits[2] << 64);
            if (bits[3] < 0)
                numerator = -numerator;
            return new(numerator, BigInteger.Pow(10, (bits[3] >> 16) & 255));
        }

        public static Ratio FromFraction(int numerator, int denominator) => new(numerator, denominator);
        public Ratio Pow(int exponent) => new(BigInteger.Pow(Numerator, exponent), BigInteger.Pow(Denominator, exponent));
        public int CompareTo(Ratio other) => (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);

        public static Ratio operator +(Ratio a, Ratio b) =>
            new(a.Numerator * b.Denominator + b.Numerator * a.Denominator, a.Denominator * b.Denominator);
        public static Ratio operator -(Ratio a, Ratio b) =>
            new(a.Numerator * b.Denominator - b.Numerator * a.Denominator, a.Denominator * b.Denominator);
        public static Ratio operator *(Ratio a, Ratio b) =>
            new(a.Numerator * b.Numerator, a.Denominator * b.Denominator);
        public static Ratio operator /(Ratio a, Ratio b) =>
            b.IsZero ? throw new DivideByZeroException() : new(a.Numerator * b.Denominator, a.Denominator * b.Numerator);
    }
}
