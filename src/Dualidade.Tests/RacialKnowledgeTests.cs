using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RacialKnowledgeTests
{
    private static SheetState Demon() => SheetRules.Create() with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture") };

    private static TalentDefinition Talent(string capability) => new($"needs-{capability}", "Racial sintético", "fixture", 1, 1, [], "Descrição", "fixture", "test-1", true, true,
        TypedPrerequisites: [new(TalentRequirementKind.LearnedCapability, capability, "fixture", CapabilityName: capability)]);

    private static Result<SheetState> Record(SheetState sheet, params RacialAbility[] known) =>
        SheetRules.Change(sheet, new(SheetAction.RecordRacialKnowledge, RacialKnowledge: known, Reason: "Aprendeu em treino"), true, [], null);

    private static Result<SheetState> Acquire(SheetState sheet, TalentDefinition talent, bool master = false) =>
        SheetRules.Change(sheet, new(SheetAction.AcquireTalent, TalentId: talent.Id), master, [talent], null);

    [Fact]
    public void AnUnlearnedAbilityBlocksItsTalentAndTheRecordOpensItToThePlayer()
    {
        var talent = Talent("Strahl");
        Assert.True(SheetCatalog.ValidateTalents([talent]).IsSuccess);
        Assert.False(Acquire(Demon(), talent).IsSuccess);
        var learned = Record(Demon(), RacialAbility.Strahl);
        Assert.True(learned.IsSuccess, learned.Error);
        var acquired = Acquire(learned.Value!, talent);
        Assert.True(acquired.IsSuccess, acquired.Error);
        Assert.Contains(acquired.Value!.Talents, item => item.DefinitionId == talent.Id);
    }

    [Fact]
    public void AnIntrinsicAbilityNeedsNoRecordAndBelongsOnlyToItsNature()
    {
        var talent = Talent("Regeneração");
        Assert.True(Acquire(Demon(), talent).IsSuccess);
        Assert.False(Acquire(SheetRules.Create(), talent).IsSuccess);
        Assert.False(Acquire(Demon() with { RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "fixture") }, talent).IsSuccess);
    }

    [Fact]
    public void OnlyTheMasterRecordsAndOnlyAbilitiesOfTheSameNature()
    {
        Assert.False(SheetRules.Change(Demon(), new(SheetAction.RecordRacialKnowledge, RacialKnowledge: [RacialAbility.Strahl], Reason: "x"), false, [], null).IsSuccess);
        Assert.False(Record(Demon(), RacialAbility.Bastion).IsSuccess);
        Assert.False(Record(SheetRules.Create(), RacialAbility.Strahl).IsSuccess);
        var erased = Record(Record(Demon(), RacialAbility.Strahl).Value!);
        Assert.True(erased.IsSuccess, erased.Error);
        Assert.Null(erased.Value!.RacialKnowledge);
    }

    [Fact]
    public void TheIndividualMasteryIsBoughtOnlyAfterLearning()
    {
        var strahl = RacialKnowledgeRules.Masteries.Single(item => item.Id == "racial-strahl");
        Assert.Equal("racial_ability_unknown", SheetRules.Change(Demon(), new(SheetAction.BuyMastery, MasteryId: strahl.Id, Rank: 1), false, [], [0, 1, 1, 1, 1, 1], [.. SheetCatalog.Masteries, .. RacialKnowledgeRules.Masteries]).Error);
        var bought = SheetRules.Change(Record(Demon(), RacialAbility.Strahl).Value!, new(SheetAction.BuyMastery, MasteryId: strahl.Id, Rank: 1), false, [], [0, 1, 1, 1, 1, 1], [.. SheetCatalog.Masteries, .. RacialKnowledgeRules.Masteries]);
        Assert.True(bought.IsSuccess, bought.Error);
        Assert.Contains(bought.Value!.Masteries, item => item.GroupId == strahl.Id && item.Rank == 1);
    }

    [Fact]
    public void TheRecordIsPrivateAndAnOldSheetKeepsItsJson()
    {
        Assert.DoesNotContain("RacialKnowledge", JsonSerializer.Serialize(SheetRules.Create()));
        var learned = Record(Demon(), RacialAbility.Strahl).Value!;
        Assert.Null(SheetRules.Project(learned, false).Private);
        Assert.Contains(RacialAbility.Strahl, SheetRules.Project(learned, true).Private!.RacialKnowledge!);
    }
}
