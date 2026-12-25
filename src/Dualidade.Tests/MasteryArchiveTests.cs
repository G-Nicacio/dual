using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryArchiveTests
{
    private static readonly int[] Costs = [0, 1, 1, 1, 1, 1];
    private static SheetState Sheet(int rank = 1, long archive = 777, decimal learning = 0) =>
        SheetRules.Create() with { Masteries = [new("bows", rank, archive, 1, learning)] };
    private static Result<SheetState> Train(SheetState sheet, decimal? percent, params string[] groups) =>
        SheetRules.Change(sheet, new(SheetAction.GrantExperience, LearningPercent: percent, RelevantMasteries: groups, Reason: "Treino"), true, [], Costs);

    [Fact]
    public void PurchaseAndGrantKeepTheArchiveAndRestartOnlyTheNewProgress()
    {
        var bought = SheetRules.Change(Sheet(learning: 40), new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 2), false, [], Costs);
        Assert.Equal(new MasteryProgress("bows", 2, 777, 2), bought.Value!.Masteries.Single());
        var granted = SheetRules.Change(Sheet(learning: 40), new(SheetAction.GrantMastery, MasteryId: "bows", Rank: 3, Reason: "Treino"), true, [], Costs);
        Assert.Equal(new MasteryProgress("bows", 3, 777, 1), granted.Value!.Masteries.Single());
    }

    [Fact]
    public void LearningPromotesCarriesTheRestAndNeverTouchesArchiveOrPurchasedPoints()
    {
        var trained = Train(Sheet(learning: 85), 40.25m, "bows");
        Assert.Equal(new MasteryProgress("bows", 2, 777, 1, 25.25m), trained.Value!.Masteries.Single());
        Assert.True(SheetRules.Validate(trained.Value).IsSuccess);
        var maximum = Train(Sheet(4, learning: 90), 500, "bows").Value!;
        Assert.Equal(new MasteryProgress("bows", 5, 777, 1), maximum.Masteries.Single());
        Assert.Equal("mastery_at_maximum", Train(maximum, 1, "bows").Error);
    }

    [Fact]
    public void InvalidOrRetiredAwardsAreRefused()
    {
        Assert.Equal("mastery_experience_retired", SheetRules.Change(Sheet(), new(SheetAction.GrantExperience, MasteryExperience: 1, RelevantMasteries: ["bows"], Reason: "Antigo"), true, [], Costs).Error);
        foreach (var percent in new decimal?[] { null, 0, -1, 1.001m }) Assert.Equal("invalid_experience", Train(Sheet(), percent, "bows").Error);
        Assert.Equal("invalid_mastery", Train(Sheet(), 1).Error);
        Assert.Equal("forbidden", SheetRules.Change(Sheet(), new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 2, LearningPercent: 1), false, [], Costs).Error);
        Assert.Equal("invalid_command", SheetRules.Change(Sheet(), new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 2, LearningPercent: 1), true, [], Costs).Error);
        foreach (var invalid in new[] { Sheet(learning: 100), Sheet(learning: -1), Sheet(learning: 1.001m), Sheet(5, learning: 1) })
            Assert.Equal("invalid_sheet", SheetRules.Validate(invalid).Error);
    }

    [Fact]
    public void OldSheetsReadAsZeroAndSerializeUnchanged()
    {
        const string old = """{"GroupId":"bows","Rank":2,"Experience":777,"PurchasedPoints":1}""";
        var progress = JsonSerializer.Deserialize<MasteryProgress>(old)!;
        Assert.Equal(0, progress.LearningPercent);
        Assert.Equal(old, JsonSerializer.Serialize(progress));
        Assert.DoesNotContain("LearningPercent", JsonSerializer.Serialize(new SheetChange(SheetAction.BuyMastery)));
    }
}
