using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class TalentRequirementTests
{
    private static TalentDefinition Legacy(string id = "fixture-base") =>
        new(id, "Talento sintético", "fixture", 1, 1, [], "Descrição sintética", "fixture", "test-1", true, true);

    private static TalentRequirement ClassRequirement() =>
        new(TalentRequirementKind.CharacterClass, "Sobrenatural", "fixture", CharacterClass.Supernatural);

    private static TalentRequirement Capability(TalentRequirementKind kind = TalentRequirementKind.LearnedCapability) =>
        new(kind, "PRIVATE_FIXTURE_REQUIREMENT", "PRIVATE_FIXTURE_SOURCE", CapabilityName: "fixture-capability");

    private static TalentDefinition Draft(params TalentRequirement[] requirements) =>
        Legacy("fixture-draft") with { Verified = false, Public = false, TypedPrerequisites = requirements };

    [Fact]
    public void LegacyJsonShapeAndAcquisitionArePreserved()
    {
        var legacy = Legacy();
        var json = JsonSerializer.Serialize(legacy);
        Assert.DoesNotContain("TypedPrerequisites", json);
        var restored = JsonSerializer.Deserialize<TalentDefinition>(json)!;
        Assert.Null(restored.TypedPrerequisites);
        Assert.True(SheetCatalog.ValidateTalents([restored]).IsSuccess);
        var result = SheetRules.Change(SheetRules.Create(), new(SheetAction.AcquireTalent, TalentId: legacy.Id), false, [restored], null);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(legacy.Id, Assert.Single(result.Value!.Talents).DefinitionId);
    }

    [Fact]
    public void TypedDraftPreservesOriginalTextAndIndependentIdDependencies()
    {
        var draft = Draft(ClassRequirement(), Capability()) with { Prerequisites = ["fixture-base"] };
        Assert.True(SheetCatalog.ValidateTalents([Legacy(), draft]).IsSuccess);
        var restored = JsonSerializer.Deserialize<TalentDefinition>(JsonSerializer.Serialize(draft))!;
        Assert.Equal(draft.TypedPrerequisites!, restored.TypedPrerequisites!);
        Assert.Equal(draft.Prerequisites, restored.Prerequisites);
        Assert.False(SheetCatalog.IsPublishedTalent(restored));
        Assert.False(SheetCatalog.ValidateTalents([restored]).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents([restored with { Prerequisites = [restored.Id] }]).IsSuccess);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CapabilityRequirementsCannotBePublishedOrVerifiedYet(bool published, bool verified)
    {
        var draft = Draft(ClassRequirement(), Capability()) with { Public = published, Verified = verified };
        Assert.False(SheetCatalog.ValidateTalents([draft]).IsSuccess);
        Assert.False(SheetCatalog.IsPublishedTalent(draft));
    }

    [Fact]
    public void MalformedOrDuplicateRequirementsAreRejected()
    {
        var requirement = ClassRequirement();
        foreach (var invalid in new[]
        {
            requirement with { Kind = (TalentRequirementKind)999 },
            requirement with { RequiredClass = null },
            requirement with { RequiredClass = (CharacterClass)999 },
            requirement with { CapabilityName = "fixture" },
            requirement with { SourceText = "" },
            requirement with { Source = " " },
            Capability() with { RequiredClass = CharacterClass.Martial },
            Capability() with { CapabilityName = "" }
        })
        {
            Assert.False(SheetCatalog.ValidateTalents([Draft(invalid)]).IsSuccess);
        }
        Assert.False(SheetCatalog.ValidateTalents([Draft(new TalentRequirement[] { null! })]).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents([Draft(requirement, requirement)]).IsSuccess);
    }

    [Fact]
    public void ClassDiagnosticUsesHistoricalClassAndDoesNotInferMartialFromMissingData()
    {
        var requirement = ClassRequirement();
        var sheet = SheetRules.Create();
        Assert.Equal(TalentRequirementState.Unsatisfied, TalentRequirementRules.Assess(requirement, sheet));
        Assert.Equal(TalentRequirementState.Unknown, TalentRequirementRules.Assess(requirement, sheet with { HistoricalClass = null }));
        var supernatural = sheet with { HistoricalClass = CharacterClass.Supernatural };
        Assert.False(SheetRules.HasSupernaturalAccess(supernatural));
        Assert.Equal(TalentRequirementState.Satisfied, TalentRequirementRules.Assess(requirement, supernatural));
        var current = sheet with { Secrets = sheet.Secrets with { Access = new(OtherSupernatural: true) } };
        Assert.Equal(TalentRequirementState.Satisfied, TalentRequirementRules.Assess(requirement, current));
    }

    [Theory]
    [InlineData(TalentRequirementKind.LearnedCapability)]
    [InlineData(TalentRequirementKind.UnspecifiedCapability)]
    public void CapabilityLabelsAreNotProofOfLearningOrAccess(TalentRequirementKind kind)
    {
        var requirement = Capability(kind);
        var sheet = SheetRules.Create() with
        {
            Secrets = new(Access: new(Innate: true)),
            Masteries = [new("fixture-capability", 5, 0)]
        };
        Assert.True(SheetCatalog.ValidateTalents([Draft(requirement)]).IsSuccess);
        Assert.Equal(TalentRequirementState.Unknown, TalentRequirementRules.Assess(requirement, sheet));
    }

    [Fact]
    public void EvenSatisfiedDraftDoesNotAuthorizeAcquisitionOrExposeDraftDependency()
    {
        var draft = Draft(ClassRequirement());
        var sheet = SheetRules.Create() with { HistoricalClass = CharacterClass.Supernatural };
        Assert.Equal(TalentRequirementState.Satisfied, TalentRequirementRules.Assess(ClassRequirement(), sheet));
        var before = JsonSerializer.Serialize(sheet);
        foreach (var node in new[] { draft, draft with { Public = true }, Draft(Capability()) with { Public = true, Verified = true } })
        {
            foreach (var gm in new[] { false, true })
            {
                var result = SheetRules.Change(sheet, new(SheetAction.AcquireTalent, TalentId: node.Id), gm, [node], null);
                Assert.Equal("talent_unavailable", result.Error);
                Assert.Equal(before, JsonSerializer.Serialize(sheet));
            }
        }
        Assert.False(SheetCatalog.ValidateTalents([draft, Legacy() with { Prerequisites = [draft.Id] }]).IsSuccess);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void HalfPublishedClassRequirementIsRejected(bool published, bool verified) =>
        Assert.False(SheetCatalog.ValidateTalents([Draft(ClassRequirement()) with { Public = published, Verified = verified }]).IsSuccess);

    [Fact]
    public void PublishedClassRequirementIsCheckedWhenTheTalentIsBought()
    {
        var node = Draft(ClassRequirement()) with { Public = true, Verified = true };
        Assert.True(SheetCatalog.ValidateTalents([node]).IsSuccess);
        Assert.True(SheetCatalog.IsPublishedTalent(node));
        var buy = new SheetChange(SheetAction.AcquireTalent, TalentId: node.Id);
        var martial = SheetRules.Create();
        // Nem o mestre compra por fora do requisito, e classe sem registro não conta como atendida.
        foreach (var sheet in new[] { martial, martial with { HistoricalClass = null } })
            foreach (var gm in new[] { false, true })
                Assert.Equal("talent_unavailable", SheetRules.Change(sheet, buy, gm, [node], null).Error);
        var bought = SheetRules.Change(martial with { HistoricalClass = CharacterClass.Supernatural }, buy, false, [node], null);
        Assert.True(bought.IsSuccess, bought.Error);
        Assert.Equal(node.Id, Assert.Single(bought.Value!.Talents).DefinitionId);
    }

    [Fact]
    public void ReservedRequirementsStayOutOfPlayerProjectionEvenInInvalidStoredCatalog()
    {
        var gm = Guid.NewGuid();
        var player = Guid.NewGuid();
        var draft = Draft(Capability()) with { Public = true, Verified = true };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0,
            [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player)], [], [], [], [], [], [], [], [],
            TalentCatalog: [Legacy(), draft]);
        var playerView = AccessPolicy.Project(state, player)!;
        Assert.Equal("fixture-base", Assert.Single(playerView.TalentCatalog!).Id);
        Assert.DoesNotContain("PRIVATE_FIXTURE", JsonSerializer.Serialize(playerView));
        Assert.Contains("PRIVATE_FIXTURE", JsonSerializer.Serialize(AccessPolicy.Project(state, gm)));
    }
}
