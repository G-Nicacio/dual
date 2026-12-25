using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class MasteryArchiveTests
{
    private static readonly int[] Costs = [0, 1, 1, 1, 1, 1];
    private static SheetState Sheet(int rank = 1, long archive = 777, decimal learning = 0) =>
        SheetRules.Create() with { Masteries = [new("bows", rank, archive, 1, learning)] };

    [Fact]
    public void PurchaseAndGrantKeepTheArchiveAndRestartOnlyTheNewProgress()
    {
        var bought = SheetRules.Change(Sheet(learning: 40), new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 2), false, [], Costs);
        Assert.Equal(new MasteryProgress("bows", 2, 777, 2), bought.Value!.Masteries.Single());
        var granted = SheetRules.Change(Sheet(learning: 40), new(SheetAction.GrantMastery, MasteryId: "bows", Rank: 3, Reason: "Treino"), true, [], Costs);
        Assert.Equal(new MasteryProgress("bows", 3, 777, 1), granted.Value!.Masteries.Single());
    }

    [Fact]
    public void NoCommandAwardsProgressBeforeTheCombatIntegration()
    {
        Result<SheetState> Award(SheetState sheet, long experience) => SheetRules.Change(sheet,
            new(SheetAction.GrantExperience, MasteryExperience: experience, RelevantMasteries: ["bows"], Reason: "Treino"), true, [], Costs);
        Assert.Equal("mastery_experience_retired", Award(Sheet(), 1).Error);
        Assert.Equal("mastery_experience_retired", Award(Sheet(), -1).Error);
        Assert.Equal("mastery_learning_pending", Award(Sheet(), 0).Error);
        Assert.Equal("forbidden", SheetRules.Change(Sheet(), new(SheetAction.GrantExperience, RelevantMasteries: ["bows"]), false, [], Costs).Error);
    }

    [Fact]
    public void StoredProgressMustBeARepresentablePercentage()
    {
        Assert.True(SheetRules.Validate(Sheet(learning: 99.99m)).IsSuccess);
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
    }
}
