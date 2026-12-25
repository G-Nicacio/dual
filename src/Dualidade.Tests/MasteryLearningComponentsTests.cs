using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryLearningComponentsTests
{
    private static CampaignState Fixture()
    {
        var actor = Guid.NewGuid();
        var definitions = ReviewedMasteryLearning.Definitions();
        var sheet = SheetRules.Create() with
        {
            Level = 6,
            Talents = definitions.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray(),
            Masteries = [new("short-blades", 2, 19, 2)]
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
    private static SheetState Sheet(CampaignState state) => state.Characters.Single().Sheet!;
    private static MasteryLearningComponentsQuote Quote(CampaignState state, MasteryLearningInput input, SheetState? sheet = null)
    {
        var result = MasteryLearningComponents.Quote(state, sheet ?? Sheet(state), input);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<MasteryLearningComponentsQuote>(result.Value);
    }

    [Fact]
    public void AllComponentsAreSeparateAndTransferReplacesBaselineRate()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var quote = Quote(state, Input());
        Assert.Equal(new[] { "MT01", "MT02", "MT03", "MT04", "MT05" }, quote.ActiveTalentIds);
        Assert.Equal(MasteryLearningLaboratory.Quote(Input()).Value, quote.Baseline);
        Assert.Equal<decimal?>(10, quote.Baseline.NaturalBasis);
        Assert.Equal<decimal?>(10, quote.Baseline.FormalBasis);
        Assert.Equal(new MasteryLearningComponent(.15m, 1.5m), quote.MT01);
        Assert.Equal(new MasteryLearningComponent(.15m, 1.5m), quote.MT02);
        Assert.Equal(new MasteryLearningComponent(.25m, 2.5m), quote.MT04);
        Assert.Equal(new MasteryLearningComponent(.25m, 2.5m), quote.MT05);
        Assert.Equal<decimal?>(.4m, quote.Baseline.TransferFraction);
        Assert.Equal<decimal?>(4, quote.Baseline.TransferIncrement);
        Assert.Equal(new MasteryLearningTransferComponent(.07m, .56m, 5.6m), quote.Transfer);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal(new MasteryProgress("short-blades", 2, 19, 2), Assert.Single(Sheet(state).Masteries));
    }

    [Theory]
    [InlineData(MasteryLearningOrigin.Unclassified)]
    [InlineData(MasteryLearningOrigin.FinalAward)]
    public void FinalOrUnclassifiedInputHasNoComponentsEvenWithFullAuthority(MasteryLearningOrigin origin)
    {
        var quote = Quote(Fixture(), Input() with { Origin = origin, Related = null, Amount = decimal.MaxValue });
        Assert.Equal(5, quote.ActiveTalentIds.Count);
        Assert.Equal(decimal.MaxValue, quote.Baseline.InputAmount);
        Assert.Null(quote.MT01);
        Assert.Null(quote.MT02);
        Assert.Null(quote.Transfer);
        Assert.Null(quote.MT04);
        Assert.Null(quote.MT05);
    }

    [Fact]
    public void NaturalWithoutFormalClassificationDoesNotApplyMT04()
    {
        var quote = Quote(Fixture(), Input() with { Origin = MasteryLearningOrigin.Natural });
        Assert.NotNull(quote.MT01);
        Assert.NotNull(quote.MT02);
        Assert.NotNull(quote.MT05);
        Assert.Null(quote.MT04);
        Assert.Equal(new MasteryLearningTransferComponent(.07m, .56m, 5.6m), quote.Transfer);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    public void MT05UsesOnlySuppliedCurrentTargetRank(int rank, bool applies)
    {
        var state = Fixture();
        var input = Input() with { CurrentRank = rank };
        var quote = Quote(state, input);
        Assert.Equal(applies, quote.MT05 is not null);
        Assert.Equal(quote.MT05, Quote(state, input, Sheet(state) with { Level = 1 }).MT05);
        Assert.Equal(new MasteryLearningComponent(.15m, 1.5m), quote.MT01);
        Assert.Equal(new MasteryLearningComponent(.25m, 2.5m), quote.MT04);
    }

    [Theory]
    [InlineData("MT01", false, false, false, false, false)]
    [InlineData("MT02", true, false, true, false, false)]
    [InlineData("MT03", true, true, false, true, false)]
    [InlineData("MT04", true, true, true, false, false)]
    [InlineData("MT05", true, true, true, true, false)]
    public void RevocationRecomputesAllDependentComponents(string id, bool mt01, bool mt02, bool mt03, bool mt04, bool mt05)
    {
        var state = Fixture();
        var revoked = state with { TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(a => a.Definition.Id != id).ToArray() };
        var quote = Quote(revoked, Input());
        Assert.Equal(mt01, quote.MT01 is not null);
        Assert.Equal(mt02, quote.MT02 is not null);
        Assert.Equal(mt04, quote.MT04 is not null);
        Assert.Equal(mt05, quote.MT05 is not null);
        Assert.Equal(mt03 ? new MasteryLearningTransferComponent(.07m, .56m, 5.6m) : new(.05m, .4m, 4), quote.Transfer);
        Assert.Equal(5, Quote(state, Input()).ActiveTalentIds.Count);
    }

    [Theory]
    [InlineData("duplicate-approval")]
    [InlineData("wrong-fingerprint")]
    [InlineData("missing-acquisition")]
    [InlineData("wrong-definition")]
    public void InvalidRootAuthorityCannotApplyAnyTalent(string alteration)
    {
        var state = Fixture();
        var sheet = Sheet(state);
        var approvals = state.TalentExecutorAuthorizations!;
        var catalog = state.TalentCatalog!;
        var root = approvals.Single(a => a.Definition.Id == "MT01");
        if (alteration == "duplicate-approval")
            state = state with { TalentExecutorAuthorizations = [.. approvals, root] };
        else if (alteration == "wrong-fingerprint")
            state = state with { TalentExecutorAuthorizations = approvals.Select(a => a == root ? a with { Fingerprint = "other" } : a).ToArray() };
        else if (alteration == "missing-acquisition")
            sheet = sheet with { Talents = sheet.Talents.Where(t => t.DefinitionId != "MT01").ToArray() };
        else
            state = state with { TalentCatalog = catalog.Select(d => d.Id == "MT01" ? d with { Description = "other" } : d).ToArray() };
        var quote = Quote(state, Input(), sheet);
        Assert.Empty(quote.ActiveTalentIds);
        Assert.Null(quote.MT01);
        Assert.Null(quote.MT02);
        Assert.Null(quote.MT04);
        Assert.Null(quote.MT05);
        Assert.Equal(new MasteryLearningTransferComponent(.05m, .4m, 4), quote.Transfer);
    }

    [Fact]
    public void UnknownRelationsRemainUnknownEvenWithMT03AndEmptyIsZero()
    {
        var state = Fixture();
        var input = Input() with { Related = null };
        Assert.Equal(new MasteryLearningTransferComponent(.07m, null, null), Quote(state, input).Transfer);
        Assert.Equal(new MasteryLearningTransferComponent(.07m, 0, 0), Quote(state, input with { Related = [] }).Transfer);
        Assert.Equal(new MasteryLearningTransferComponent(.05m, null, null), Quote(state with { TalentExecutorAuthorizations = null }, input).Transfer);
    }

    [Fact]
    public void DecimalFractionsAndZeroAreNotRoundedOrConfusedWithInapplicability()
    {
        var state = Fixture();
        var input = Input() with { Amount = .01m, Related = [new("other", 1)] };
        var quote = Quote(state, input);
        Assert.Equal(new MasteryLearningComponent(.15m, .0015m), quote.MT01);
        Assert.Equal(new MasteryLearningComponent(.25m, .0025m), quote.MT05);
        Assert.Equal(new MasteryLearningTransferComponent(.07m, .07m, .0007m), quote.Transfer);
        var zero = Quote(state, input with { Amount = 0 });
        Assert.Equal(new MasteryLearningComponent(.15m, 0), zero.MT01);
        Assert.Equal(new MasteryLearningTransferComponent(.07m, .07m, 0), zero.Transfer);
    }

    [Theory]
    [InlineData("short-blades", 1)]
    [InlineData("SHORT-BLADES", 1)]
    [InlineData("other", 6)]
    public void InvalidRelationsFailBeforeAnyComponents(string id, int rank)
    {
        var state = Fixture();
        var result = MasteryLearningComponents.Quote(state, Sheet(state), Input() with { Related = [new(id, rank)] });
        Assert.Equal("invalid_mastery_learning_relationship", result.Error);
        Assert.Null(result.Value);
    }

    [Fact]
    public void MT03OverflowFailsWithoutPartialQuoteWhileBaselineRemainsValid()
    {
        var state = Fixture();
        var input = Input() with { Amount = decimal.MaxValue, Related = [new("b", 5), new("c", 5), new("d", 5)] };
        Assert.True(MasteryLearningLaboratory.Quote(input).IsSuccess);
        var result = MasteryLearningComponents.Quote(state, Sheet(state), input);
        Assert.Equal("mastery_learning_decimal_overflow", result.Error);
        Assert.Null(result.Value);
        Assert.True(MasteryLearningComponents.Quote(state with { TalentExecutorAuthorizations = null }, Sheet(state), input).IsSuccess);
    }

    [Fact]
    public void DuplicateRelationsAndFinalAwardWithRelationsKeepOriginalLaboratoryErrors()
    {
        var state = Fixture();
        var input = Input();
        Assert.Equal("invalid_mastery_learning_relationship", MasteryLearningComponents.Quote(state, Sheet(state),
            input with { Related = [new("other", 5), new("OTHER", 2)] }).Error);
        Assert.Equal("mastery_learning_relationship_context_required", MasteryLearningComponents.Quote(state, Sheet(state),
            input with { Origin = MasteryLearningOrigin.FinalAward }).Error);
    }
}
