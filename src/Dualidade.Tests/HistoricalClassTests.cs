using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class HistoricalClassTests
{
    private static SheetState Configure(SheetState sheet, ProgressionAccess access, CharacterClass? historical = null)
    {
        var result = SheetRules.Change(sheet, new(SheetAction.Configure, Secrets: sheet.Secrets with { Access = access },
            HistoricalClass: historical, Reason: "Decisão explícita de teste"), true, [], null);
        Assert.True(result.IsSuccess, result.Error); return result.Value!;
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LosingAndRestoringAccessKeepsClassDevelopmentAndNaturalCap(bool avatar)
    {
        var seed = SheetRules.Create() with { Secrets = new(Access: new(Avatar: avatar)) };
        var sheet = Configure(seed, new(Relic: true, FirstEcho: !avatar, Avatar: avatar)) with
        {
            Level = 8,
            Experience = SheetRules.ExperienceToReach(8),
            CurrentHp = 27,
            CurrentEnergy = 11,
            Masteries = [new("long-blades", 4, 17, 0)]
        };
        var before = sheet;
        sheet = Configure(sheet, new(FirstEcho: !avatar, Avatar: avatar));
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet)); Assert.Equal(10, SheetRules.Cap(sheet));
        Assert.Equal(before.Level, sheet.Level); Assert.Equal(before.Attributes, sheet.Attributes); Assert.Equal(before.Masteries, sheet.Masteries);
        Assert.Equal(before.CurrentHp, sheet.CurrentHp); Assert.Equal(before.CurrentEnergy, sheet.CurrentEnergy);
        Assert.Equal("general_experience_retired", SheetRules.Change(sheet, new(SheetAction.GrantExperience, LevelExperience: 1, Reason: "Teste"), true, [], null).Error);
        sheet = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet)); Assert.Equal(10, SheetRules.Cap(sheet));
        sheet = Configure(sheet, new(Relic: true, FirstEcho: !avatar, Avatar: avatar));
        Assert.Equal(10, SheetRules.Cap(sheet)); Assert.Equal(8, sheet.Level); Assert.Equal(before.Experience, sheet.Experience);
    }
    [Fact]
    public void OtherSourcesAndManagedAccessDetermineCapWithoutErasingClass()
    {
        var sheet = Configure(SheetRules.Create(), new(Relic: true, Innate: true, FirstEcho: true));
        sheet = Configure(sheet, new(Innate: true, FirstEcho: true)); Assert.Equal(10, SheetRules.Cap(sheet));
        sheet = Configure(sheet, new(OtherSupernatural: true, FirstEcho: true)) with { ManagedAccess = new(false, false) };
        Assert.Equal(10, SheetRules.Cap(sheet));
        sheet = Configure(sheet, new(FirstEcho: true));
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet)); Assert.Equal(10, SheetRules.Cap(sheet));
        Assert.Equal("historical_class_cannot_regress", SheetRules.Change(sheet, new(SheetAction.Configure, Secrets: sheet.Secrets,
            HistoricalClass: CharacterClass.Martial, Reason: "Tentativa"), true, [], null).Error);
    }
    [Fact]
    public void AmbiguousLegacyNeedsExplicitClassOnlyForProgressionAndDoesNotLeakPrivateState()
    {
        var sheet = SheetRules.Create() with { HistoricalClass = null, AllocationPending = false };
        Assert.Null(SheetRules.Class(sheet)); Assert.Null(SheetRules.Cap(sheet)); Assert.True(SheetRules.CanEnterEncounter(sheet));
        Assert.True(SheetRules.Validate(sheet).IsSuccess);
        Assert.Equal("historical_class_resolution_required", SheetRules.Change(sheet, new(SheetAction.AdvanceLevel, Reason: "Teste"), true, [], null).Error);
        var gm = SheetRules.Project(sheet, true); Assert.True(gm.Private!.ClassResolutionRequired); Assert.Null(gm.Private.LevelCap);
        var player = SheetRules.Project(sheet, false); Assert.Null(player.Private);
        Assert.DoesNotContain("historical_class_resolution_required", player.PendingRules);
        Assert.Equal("forbidden", SheetRules.Change(sheet, new(SheetAction.Configure, Secrets: sheet.Secrets,
            HistoricalClass: CharacterClass.Supernatural, Reason: "Tentativa de jogador"), false, [], null).Error);
        var resolved = Configure(sheet, new(), CharacterClass.Supernatural);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(resolved)); Assert.Equal(6, SheetRules.Cap(resolved));
        Assert.Equal(sheet.Level, resolved.Level); Assert.Equal(sheet.Experience, resolved.Experience);
        var positiveLegacy = sheet with { Secrets = sheet.Secrets with { Access = new(Relic: true) } };
        Assert.Equal(CharacterClass.Supernatural, Configure(positiveLegacy, new()).HistoricalClass);
    }
    [Fact]
    public void NewMartialSheetDoesNotBecomeSupernaturalFromEchoOrAvatarAlone()
    {
        var sheet = SheetRules.Create(); Assert.Equal(CharacterClass.Martial, SheetRules.Class(sheet)); Assert.Equal(4, SheetRules.Cap(sheet));
        var legacy = sheet with { Secrets = new(Access: new(Avatar: true)) };
        Assert.Equal(CharacterClass.Martial, SheetRules.Class(legacy)); Assert.Equal(6, SheetRules.Cap(legacy));
        sheet = Configure(sheet, new(FirstEcho: true)); Assert.Equal(CharacterClass.Martial, SheetRules.Class(sheet)); Assert.Equal(6, SheetRules.Cap(sheet));
    }
    private static CampaignState Snapshot(SheetState sheet, long revision) => new(Guid.NewGuid(), "Campanha sintética", revision,
        [], [new(Guid.Empty, "Personagem sintético", "", "", "", true, null, Sheet: sheet)], [], [], [], [], [], [], []);
    private static CampaignState Persisted(CampaignState state) => JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
    [Fact]
    public void RestoreBoundaryAfterAcquisitionRestoresAccessWithoutLosingHistoricalClass()
    {
        var acquired = Configure(SheetRules.Create(), new(Relic: true, FirstEcho: true)) with
        {
            Level = 8,
            Experience = SheetRules.ExperienceToReach(8),
            CurrentHp = 27,
            CurrentEnergy = 11,
            Masteries = [new("long-blades", 4, 17, 0)]
        };
        var saved = Persisted(Snapshot(acquired, 10));
        var lost = Configure(acquired, new(FirstEcho: true));
        var current = saved with { Revision = 20, Characters = [saved.Characters.Single() with { Sheet = lost }] };
        Assert.Equal(10, SheetRules.Cap(lost));
        var correction = Guid.NewGuid(); var invalidated = Guid.NewGuid();
        var restored = TableRules.Restore(current, saved, correction, [invalidated], "Desfazer perda de acesso sintética");
        var sheet = restored.Characters.Single().Sheet!;
        Assert.Equal(CharacterClass.Supernatural, sheet.HistoricalClass); Assert.True(SheetRules.HasSupernaturalAccess(sheet));
        Assert.Equal(10, SheetRules.Cap(sheet)); Assert.Equal(8, sheet.Level);
        Assert.Equal(acquired.Experience, sheet.Experience); Assert.Equal(acquired.Attributes, sheet.Attributes);
        Assert.Equal(acquired.Masteries, sheet.Masteries); Assert.Equal(27, sheet.CurrentHp); Assert.Equal(11, sheet.CurrentEnergy);
        Assert.Equal(20, restored.Revision); var recorded = Assert.Single(restored.Table!.Corrections!);
        Assert.Contains(invalidated, recorded.InvalidatedCommands); Assert.Equal(correction, recorded.CommandId);
    }
    [Fact]
    public void RestoreBeforeAcquisitionCanInvalidateThatAcquisitionWithoutInventingPermanentGrant()
    {
        var before = SheetRules.Create(); var saved = Persisted(Snapshot(before, 10));
        var acquired = Configure(before, new(Relic: true, FirstEcho: true));
        var current = saved with { Revision = 20, Characters = [saved.Characters.Single() with { Sheet = acquired }] };
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(acquired));
        var restored = TableRules.Restore(current, saved, Guid.NewGuid(), [Guid.NewGuid()], "Invalidar aquisição sintética");
        var sheet = restored.Characters.Single().Sheet!;
        Assert.Equal(CharacterClass.Martial, sheet.HistoricalClass); Assert.False(SheetRules.HasSupernaturalAccess(sheet));
        Assert.Equal(4, SheetRules.Cap(sheet)); Assert.Equal(before.Level, sheet.Level); Assert.Equal(before.Experience, sheet.Experience);
        Assert.Null(sheet.Secrets.Access); Assert.Single(restored.Table!.Corrections!);
    }
    [Fact]
    public void RestoreAmbiguousLegacyCheckpointRequiresDecisionAgainWithoutGrantingOrBlockingOrdinaryPlay()
    {
        var legacy = SheetRules.Create() with { HistoricalClass = null, AllocationPending = false, CurrentHp = 27, CurrentEnergy = 11 };
        var saved = Persisted(Snapshot(legacy, 10));
        var resolved = Configure(legacy, new(), CharacterClass.Supernatural);
        var current = saved with { Revision = 20, Characters = [saved.Characters.Single() with { Sheet = resolved }] };
        var restored = TableRules.Restore(current, saved, Guid.NewGuid(), [Guid.NewGuid()], "Invalidar resolução sintética do legado");
        var sheet = restored.Characters.Single().Sheet!;
        Assert.Null(sheet.HistoricalClass); Assert.Null(SheetRules.Class(sheet)); Assert.Null(SheetRules.Cap(sheet));
        Assert.True(SheetRules.CanEnterEncounter(sheet)); Assert.True(SheetRules.Validate(sheet).IsSuccess);
        Assert.True(SheetRules.Project(sheet, true).Private!.ClassResolutionRequired);
        Assert.Equal("historical_class_resolution_required", SheetRules.Change(sheet, new(SheetAction.AdvanceLevel, Reason: "Teste"), true, [], null).Error);
        Assert.Equal(1, sheet.Level); Assert.Equal(0, sheet.Experience); Assert.Equal(27, sheet.CurrentHp); Assert.Equal(11, sheet.CurrentEnergy);
        Assert.Null(SheetRules.Project(sheet, false).Private);
    }
}
