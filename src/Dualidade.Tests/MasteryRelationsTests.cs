using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryRelationsTests
{
    [Theory]
    [InlineData("short-blades", "long-blades,polearms")]
    [InlineData("long-blades", "short-blades,polearms")]
    [InlineData("polearms", "short-blades,long-blades,blunt")]
    [InlineData("blunt", "polearms,flexible")]
    [InlineData("flexible", "blunt")]
    [InlineData("bows", "crossbows")]
    [InlineData("crossbows", "bows")]
    [InlineData("firearms", "")]
    [InlineData("shields", "")]
    [InlineData("martial-arts", "")]
    public void FamiliesRelateExactlyAsApproved(string group, string expected) =>
        Assert.Equal(expected, string.Join(',', MasteryRelations.For(group)!));

    [Theory]
    [InlineData("vox")]
    [InlineData("fixture-individual")]
    public void UndecidedGroupsStayUnknown(string group)
    {
        Assert.Null(MasteryRelations.For(group));
        Assert.Null(MasteryRelations.Ranks(SheetRules.Create(), group));
    }

    [Fact]
    public void OnlyDirectRanksOnTheSheetTransfer()
    {
        var sheet = SheetRules.Create() with { Masteries = [new("short-blades", 5, 0), new("blunt", 4, 0), new("bows", 3, 0)] };
        MasteryLearningQuote Quote(string target) => MasteryLearningLaboratory.Quote(
            new(target, 0, 10, MasteryLearningOrigin.Natural, MasteryRelations.Ranks(sheet, target))).Value!;
        Assert.Equal(.25m, Quote("long-blades").TransferFraction);
        Assert.Equal(.45m, Quote("polearms").TransferFraction);
        Assert.Equal(.20m, Quote("flexible").TransferFraction);
        Assert.Equal(0m, Quote("firearms").TransferFraction);
        Assert.Null(Quote("vox").TransferFraction);
    }
}
