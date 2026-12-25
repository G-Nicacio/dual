using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryLearningLaboratoryTests
{
    [Theory]
    [InlineData(MasteryLearningOrigin.Unclassified)]
    [InlineData(MasteryLearningOrigin.FinalAward)]
    public void UnclassifiedOrAlreadyFinalAmountsAreNotRecalculated(MasteryLearningOrigin origin)
    {
        var quote = Value(new("a", 2, decimal.MaxValue, origin));
        Assert.Equal(decimal.MaxValue, quote.InputAmount);
        Assert.Equal(origin, quote.Origin);
        Assert.Null(quote.NaturalBasis);
        Assert.Null(quote.FormalBasis);
        Assert.Null(quote.RelatedRanks);
        Assert.Null(quote.TransferFraction);
        Assert.Null(quote.TransferIncrement);
    }

    [Fact]
    public void FormalTrainingIsAlsoNaturalAndBothBasesReferToTheSameAmount()
    {
        var input = new MasteryLearningInput("a", 1, 2.5m, MasteryLearningOrigin.NaturalFormalTraining, [new("b", 5)]);
        var quote = Value(input);
        Assert.Equal<decimal?>(2.5m, quote.NaturalBasis);
        Assert.Equal<decimal?>(2.5m, quote.FormalBasis);
        Assert.Equal<decimal?>(.625m, quote.TransferIncrement);
        Assert.Equal(2.5m, quote.InputAmount);
        var natural = Value(input with { Origin = MasteryLearningOrigin.Natural });
        Assert.Null(natural.FormalBasis);
        Assert.Equal(quote.NaturalBasis, natural.NaturalBasis);
        Assert.Equal(quote.TransferIncrement, natural.TransferIncrement);
    }

    [Fact]
    public void MissingRelationshipEvidenceIsNotAnExplicitEmptySet()
    {
        var input = new MasteryLearningInput("a", 0, 1.25m, MasteryLearningOrigin.Natural);
        var missing = Value(input);
        Assert.Null(missing.RelatedRanks);
        Assert.Null(missing.TransferFraction);
        Assert.Null(missing.TransferIncrement);
        var empty = Value(input with { Related = [] });
        Assert.Equal<long?>(0, empty.RelatedRanks);
        Assert.Equal<decimal?>(0, empty.TransferFraction);
        Assert.Equal<decimal?>(0, empty.TransferIncrement);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void RankIsContextOnlyAndTransferAccumulatesOtherRanks(int rank)
    {
        MasteryLearningRelatedRank[] relations = [new("b", 5), new("c", 3), new("d", 0), new("e", 2)];
        var input = new MasteryLearningInput("a", rank, 2.5m, MasteryLearningOrigin.Natural, relations);
        var quote = Value(input);
        Assert.Equal(rank, quote.CurrentRank);
        Assert.Equal("a", quote.TargetId);
        Assert.Equal<long?>(10, quote.RelatedRanks);
        Assert.Equal<decimal?>(.5m, quote.TransferFraction);
        Assert.Equal<decimal?>(1.25m, quote.TransferIncrement);
        Assert.Equal(quote, Value(input with { Related = relations.Reverse().ToArray() }));
        Assert.Equal(5, relations[0].Rank);
    }

    [Theory]
    [InlineData("a", 1)]
    [InlineData("A", 1)]
    [InlineData("", 1)]
    [InlineData(" b", 1)]
    [InlineData("b", -1)]
    [InlineData("b", 6)]
    public void InvalidRelationAssertionsFailClosed(string id, int rank)
    {
        var result = MasteryLearningLaboratory.Quote(new("a", 0, 1, MasteryLearningOrigin.Natural, [new(id, rank)]));
        Assert.Equal("invalid_mastery_learning_relationship", result.Error);
        Assert.Null(result.Value);
    }

    [Fact]
    public void DuplicateRelationsCannotContributeTwice()
    {
        var result = MasteryLearningLaboratory.Quote(new("a", 0, 1, MasteryLearningOrigin.Natural, [new("b", 5), new("B", 5)]));
        Assert.Equal("invalid_mastery_learning_relationship", result.Error);
    }

    [Theory]
    [InlineData(MasteryLearningOrigin.Unclassified)]
    [InlineData(MasteryLearningOrigin.FinalAward)]
    public void RelationshipsCannotConvertAFinalOrUnclassifiedAmountToBase(MasteryLearningOrigin origin)
    {
        var result = MasteryLearningLaboratory.Quote(new("a", 0, 5, origin, [new("b", 5)]));
        Assert.Equal("mastery_learning_relationship_context_required", result.Error);
    }

    [Theory]
    [InlineData("", 0, 1, MasteryLearningOrigin.Natural)]
    [InlineData("a", -1, 1, MasteryLearningOrigin.Natural)]
    [InlineData("a", 6, 1, MasteryLearningOrigin.Natural)]
    [InlineData("a", 0, -1, MasteryLearningOrigin.Natural)]
    [InlineData("a", 0, 1, (MasteryLearningOrigin)99)]
    public void InvalidInputsFailWithoutAQuote(string id, int rank, int amount, MasteryLearningOrigin origin)
    {
        var result = MasteryLearningLaboratory.Quote(new(id, rank, amount, origin));
        Assert.Equal("invalid_mastery_learning_input", result.Error);
        Assert.Null(result.Value);
    }

    [Fact]
    public void ZeroAndFractionalAmountsAreNotConvertedToStoredIntegerXp()
    {
        var input = new MasteryLearningInput("a", 0, .01m, MasteryLearningOrigin.Natural, [new("b", 1)]);
        Assert.Equal<decimal?>(.0005m, Value(input).TransferIncrement);
        Assert.Equal<decimal?>(0, Value(input with { Amount = 0 }).TransferIncrement);
    }

    [Fact]
    public void DecimalOverflowReturnsFailureRatherThanAnAward()
    {
        MasteryLearningRelatedRank[] relations = [new("b", 5), new("c", 5), new("d", 5), new("e", 5), new("f", 5)];
        var result = MasteryLearningLaboratory.Quote(new("a", 1, decimal.MaxValue, MasteryLearningOrigin.Natural, relations));
        Assert.Equal("mastery_learning_decimal_overflow", result.Error);
        Assert.Null(result.Value);
    }

    private static MasteryLearningQuote Value(MasteryLearningInput input)
    {
        var result = MasteryLearningLaboratory.Quote(input);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<MasteryLearningQuote>(result.Value);
    }
}
