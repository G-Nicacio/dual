using Dualidade.Domain;

namespace Dualidade.Rules;

// Standalone illustrations against the input basis, not an ordered composition of bonuses.
public sealed record MasteryLearningComponent(decimal Fraction, decimal Increment);
public sealed record MasteryLearningTransferComponent(decimal PerRankFraction, decimal? TotalFraction, decimal? Increment);
public sealed record MasteryLearningComponentsQuote(MasteryLearningQuote Baseline, IReadOnlyList<string> ActiveTalentIds,
    MasteryLearningComponent? MT01, MasteryLearningComponent? MT02, MasteryLearningTransferComponent? Transfer,
    MasteryLearningComponent? MT04, MasteryLearningComponent? MT05);

// Synthetic laboratory only: the supplied sheet establishes diagnostic talent authority, not target/rank or relation truth.
// No final XP, unit conversion, composition, rounding, grant, mutation or operational permission is produced.
public static class MasteryLearningComponents
{
    public static Result<MasteryLearningComponentsQuote> Quote(CampaignState state, SheetState sheet, MasteryLearningInput input)
    {
        var baseline = MasteryLearningLaboratory.Quote(input);
        if (!baseline.IsSuccess)
            return Result<MasteryLearningComponentsQuote>.Fail(baseline.Error!);

        var basis = baseline.Value!;
        var active = ReviewedMasteryLearning.ActiveIds(state, sheet);
        MasteryLearningComponent? Component(string id, decimal? amount, decimal fraction) =>
            amount is decimal value && active.Contains(id, StringComparer.Ordinal) ? new(fraction, value * fraction) : null;

        try
        {
            MasteryLearningTransferComponent? transfer = null;
            if (basis.NaturalBasis is decimal natural)
            {
                var perRank = active.Contains("MT03", StringComparer.Ordinal) ? .07m : .05m;
                decimal? fraction = basis.RelatedRanks is long ranks ? ranks * perRank : null;
                transfer = new(perRank, fraction, fraction is decimal value ? natural * value : null);
            }

            // Rank 0/1 is the historical Leigo/Iniciante mapping; use the supplied target rank, not overall level.
            // MT05 is illustrated only for an explicitly classified base, never an already-final/unclassified award.
            return Result<MasteryLearningComponentsQuote>.Success(new(basis, active,
                Component("MT01", basis.NaturalBasis, .15m), Component("MT02", basis.NaturalBasis, .15m), transfer,
                Component("MT04", basis.FormalBasis, .25m), Component("MT05", input.CurrentRank is 0 or 1 ? basis.NaturalBasis : null, .25m)));
        }
        catch (OverflowException)
        {
            return Result<MasteryLearningComponentsQuote>.Fail("mastery_learning_decimal_overflow");
        }
    }
}
