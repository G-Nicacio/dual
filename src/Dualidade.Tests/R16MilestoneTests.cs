using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class R16MilestoneTests
{
    [Fact]
    public void LosingAccessDoesNotReduceTheHistoricalClassCap()
    {
        var sheet = SheetRules.Create() with { HistoricalClass = CharacterClass.Supernatural, Secrets = new(Access: new(FirstEcho: true)) };
        Assert.Equal(10, SheetRules.Cap(sheet));
    }
    [Fact]
    public void GeneralExperienceCannotBeGrantedAsAnActiveCurrency()
    {
        var result = SheetRules.Change(SheetRules.Create(), new(SheetAction.GrantExperience, LevelExperience: 1000, Reason: "Synthetic old client"), true, [], null);
        Assert.False(result.IsSuccess);
    }
    [Fact]
    public void HistoricalExperienceCannotLevelUpOnOrdinaryEdits()
    {
        var sheet = SheetRules.Create() with { Experience = 3000 };
        var result = SheetRules.Change(sheet, new(SheetAction.EditProfile, Profile: sheet.Profile with { Titles = "Synthetic edit" }), true, [], null);
        Assert.True(result.IsSuccess, result.Error); Assert.Equal(1, result.Value!.Level); Assert.Equal(3000, result.Value.Experience);
    }
    [Fact]
    public void MilestonesRequireMasterReasonAndKnownClassAndNeverRefillOrConsumeHistory()
    {
        var sheet = SheetRules.Create() with { Experience = 511000, CurrentHp = 23, CurrentEnergy = 17 };
        var change = new SheetChange(SheetAction.AdvanceLevel, Reason: "Marco sintético");
        Assert.Equal("forbidden", SheetRules.Change(sheet, change, false, [], null).Error);
        Assert.Equal("reason_required", SheetRules.Change(sheet, change with { Reason = null }, true, [], null).Error);
        Assert.Equal("historical_class_resolution_required", SheetRules.Change(sheet with { HistoricalClass = null }, change, true, [], null).Error);
        var advanced = SheetRules.Change(sheet, change, true, [], null).Value!;
        Assert.Equal(2, advanced.Level); Assert.Equal(sheet.Experience, advanced.Experience);
        Assert.Equal(23, advanced.CurrentHp); Assert.Equal(17, advanced.CurrentEnergy);
        Assert.True(advanced.AllocationPending); Assert.Equal(sheet.Attributes, advanced.Attributes);
        Assert.True(SheetRules.Validate(advanced with { Experience = 0 }).IsSuccess);
        Assert.Equal("general_experience_retired", SheetRules.Change(sheet, change with { LevelExperience = 1 }, true, [], null).Error);
    }
    [Theory]
    [InlineData(CharacterClass.Martial, false, 4)]
    [InlineData(CharacterClass.Martial, true, 6)]
    [InlineData(CharacterClass.Supernatural, false, 6)]
    [InlineData(CharacterClass.Supernatural, true, 10)]
    public void NaturalCapsStopOnlyTheNextMilestone(CharacterClass kind, bool echo, int cap)
    {
        var sheet = SheetRules.Create() with { HistoricalClass = kind, Level = cap, Secrets = new(Access: new(FirstEcho: echo)) };
        Assert.Equal("level_cap_reached", SheetRules.Change(sheet, new(SheetAction.AdvanceLevel, Reason: "Marco"), true, [], null).Error);
        var trained = SheetRules.Change(sheet, new(SheetAction.GrantExperience, LearningPercent: 20, RelevantMasteries: ["bows"], Reason: "Treino"), true, [], null);
        Assert.True(trained.IsSuccess, trained.Error); Assert.Equal(20, trained.Value!.Masteries.Single().LearningPercent);
    }
    [Fact]
    public void CheckpointLegacyExperienceDoesNotReactivateOnEchoOrAvatarEdits()
    {
        var old = SheetRules.Create() with { Experience = 511000 };
        CampaignState State(SheetState sheet) => new(Guid.NewGuid(), "Sintética", 1, [], [new(Guid.Empty, "Fixture", "", "", "", true, null, Sheet: sheet)], [], [], [], [], [], [], []);
        var saved = State(old); var current = saved with { Characters = [saved.Characters.Single() with { Sheet = old with { Level = 3 } }], Revision = 8 };
        var restored = TableRules.Restore(current, saved, Guid.NewGuid(), [], "Correção sintética").Characters.Single().Sheet!;
        foreach (var access in new[] { new ProgressionAccess(FirstEcho: true), new ProgressionAccess(Avatar: true) })
        {
            var result = access.Avatar
                ? AvatarAcquisitionRules.Prepare(restored with { RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture") },
                    new(Guid.NewGuid(), "Nascimento de fixture", "Condição sintética"))
                : SheetRules.Change(restored, new(SheetAction.Configure, Secrets: restored.Secrets with { Access = access }, Reason: "Condição sintética"), true, [], null);
            Assert.True(result.IsSuccess, result.Error); Assert.Equal(1, result.Value!.Level); Assert.Equal(511000, result.Value.Experience);
        }
        Assert.Null(SheetRules.Project(restored, false).Private);
        Assert.Equal(511000, SheetRules.Project(restored, true).Private!.HistoricalExperience);
    }
}
