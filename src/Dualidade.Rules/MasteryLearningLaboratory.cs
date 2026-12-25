using Dualidade.Domain;

namespace Dualidade.Rules;

// Laboratory inputs are explicit classifications, never inferred from a GM's reason text.
public enum MasteryLearningOrigin
{
    Unclassified,
    FinalAward,
    Natural,
    NaturalFormalTraining
}

// A synthetic relation assertion supplied to the lab, not a verified catalog relationship.
public sealed record MasteryLearningRelatedRank(string GroupId, int Rank);
public sealed record MasteryLearningInput(string TargetId, int CurrentRank, decimal Amount, MasteryLearningOrigin Origin,
    IReadOnlyList<MasteryLearningRelatedRank>? Related = null);

// The bases overlap for formal training. They must not be summed as separate awards.
// No final amount, stored XP, purchased points or resulting rank is produced here.
public sealed record MasteryLearningQuote(string TargetId, int CurrentRank, decimal InputAmount, MasteryLearningOrigin Origin,
    decimal? NaturalBasis, decimal? FormalBasis, long? RelatedRanks, decimal? TransferFraction, decimal? TransferIncrement);

public static class MasteryLearningLaboratory
{
    private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id == id.Trim();

    public static Result<MasteryLearningQuote> Quote(MasteryLearningInput input)
    {
        if (!ValidId(input.TargetId) || input.CurrentRank is < 0 or > 5 || input.Amount < 0 || !Enum.IsDefined(input.Origin))
            return Fail("invalid_mastery_learning_input");

        var natural = input.Origin is MasteryLearningOrigin.Natural or MasteryLearningOrigin.NaturalFormalTraining;
        var formal = input.Origin == MasteryLearningOrigin.NaturalFormalTraining;
        if (!natural && input.Related is { Count: > 0 })
            return Fail("mastery_learning_relationship_context_required");

        long? relatedRanks = null;
        decimal? transferFraction = null;
        decimal? transferIncrement = null;
        if (natural && input.Related is not null)
        {
            // This detects duplicate supplied identifiers, not equivalence between catalog aliases.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { input.TargetId };
            long sum = 0;
            foreach (var relation in input.Related)
            {
                if (relation is null || !ValidId(relation.GroupId) || relation.Rank is < 0 or > 5 || !seen.Add(relation.GroupId))
                    return Fail("invalid_mastery_learning_relationship");
                sum += relation.Rank;
            }

            try
            {
                relatedRanks = sum;
                transferFraction = sum * .05m;
                transferIncrement = input.Amount * transferFraction.Value;
            }
            catch (OverflowException)
            {
                return Fail("mastery_learning_decimal_overflow");
            }
        }

        return Result<MasteryLearningQuote>.Success(new(input.TargetId, input.CurrentRank, input.Amount, input.Origin,
            natural ? input.Amount : null, formal ? input.Amount : null, relatedRanks, transferFraction, transferIncrement));
    }

    private static Result<MasteryLearningQuote> Fail(string error) => Result<MasteryLearningQuote>.Fail(error);
}
