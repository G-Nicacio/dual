using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxLearningTests
{
    private static readonly Guid Owner = Guid.NewGuid(), Other = Guid.NewGuid(), Character = Guid.NewGuid(), Second = Guid.NewGuid();
    internal static ManifestationDefinition Definition(string id = "test-trick", string version = "v1", int grade = 0) => new(id, version, "Fixture Vox", "Fixture", "Fixture",
        ManifestationCategory.Vox, new(EntityKind.Character), new([], MasteryId: "vox"), new(ActivationKind.Active, Recitation: "Fixture"), new(), new(), [], "Fixture", true,
        Visibility: AssetVisibility.Campaign, VoxGrade: grade);
    private static CampaignState Fixture(params ManifestationDefinition[] definitions) => new(Guid.NewGuid(), "Fixture", 1,
        [new(Owner, CampaignRole.Player), new(Other, CampaignRole.Player)],
        [new(Character, "A", "", "", "", true, null, Sheet: SheetRules.Create()), new(Second, "B", "", "", "", true, null, Sheet: SheetRules.Create())],
        [new(Character, Owner, true), new(Second, Other, true)], [], [], [], [], [], [], Assets: new(new(Manifestations: definitions)));
    private static SheetState At(CampaignState state) => state.Characters.Single(c => c.Id == Character).Sheet!;
    private static CampaignState With(CampaignState state, SheetState sheet) => state with
    {
        Characters = state.Characters.Select(c => c.Id == Character ? c with { Sheet = sheet } : c).ToList()
    };
    private static SheetChange Initialize() => new(SheetAction.InitializeVoxKnowledge, Reason: "Registro confirmado");
    private static SheetChange Learn(ManifestationDefinition d) => new(SheetAction.LearnVox, Reason: "Estudo confirmado", VoxDefinition: new(d.Id, d.Version));

    [Fact]
    public void UnknownIsNotEmptyAndLearningIsIndividualAndPermanent()
    {
        var d = Definition(); var state = Fixture(d);
        Assert.Null(SheetRules.Project(At(state), false).Vox);
        Assert.Equal("vox_knowledge_unconfirmed", VoxLearningRules.Prepare(state, Character, Learn(d), true).Error);
        var initial = VoxLearningRules.Prepare(state, Character, Initialize(), true);
        Assert.True(initial.IsSuccess, initial.Error);
        Assert.Empty(initial.Value!.VoxKnowledge!.Learned);
        Assert.Null(At(state).VoxKnowledge);
        state = With(state, initial.Value!);
        Assert.Equal("vox_knowledge_already_confirmed", VoxLearningRules.Prepare(state, Character, Initialize(), true).Error);
        var learned = VoxLearningRules.Prepare(state, Character, Learn(d), true);
        Assert.True(learned.IsSuccess, learned.Error);
        Assert.Empty(At(state).VoxKnowledge!.Learned);
        state = With(state, learned.Value!);
        Assert.Equal(new DefinitionPin(d.Id, d.Version), Assert.Single(At(state).VoxKnowledge!.Learned));
        Assert.Equal("vox_already_registered", VoxLearningRules.Prepare(state, Character, Learn(d), true).Error);
        Assert.Null(state.Characters.Single(c => c.Id == Second).Sheet!.VoxKnowledge);
        Assert.False(VoxLearningRules.SameKnowledge(initial.Value!.VoxKnowledge, learned.Value!.VoxKnowledge));
    }

    [Fact]
    public void PlayersAndSmuggledFieldsCannotEditKnowledge()
    {
        var d = Definition(); var state = Fixture(d);
        Assert.Equal("forbidden", VoxLearningRules.Prepare(state, Character, Initialize(), false).Error);
        Assert.Equal("forbidden", VoxLearningRules.Prepare(state, Character, Learn(d), false).Error);
        Assert.Equal("invalid_vox_learning_command", VoxLearningRules.Prepare(state, Character, Initialize() with { CurrentEnergy = 9000 }, true).Error);
        Assert.Equal("invalid_vox_learning_command", VoxLearningRules.Prepare(state, Character, Learn(d) with { Reason = " " }, true).Error);
        Assert.Equal("vox_campaign_context_required", SheetRules.Change(At(state), Learn(d), true, [], null).Error);
        Assert.Equal("forbidden", SheetRules.Change(At(state), new(SheetAction.Allocate, VoxDefinition: new(d.Id, d.Version)), false, [], null).Error);
    }

    [Fact]
    public void OnlyPublishedIndependentCurrentDefinitionsAreLearnable()
    {
        var d = Definition(); var v2 = d with { Version = "v2" };
        var hidden = Definition("hidden") with { Visibility = AssetVisibility.MasterOnly };
        var draft = Definition("draft") with { Verified = false };
        var legacy = Definition("legacy") with { VoxGrade = null };
        var high = Definition("high", grade: 9);
        var original = Definition("original") with { Category = ManifestationCategory.VoxZero, VoxGrade = null, VoxOriginalCreatorId = Character, Visibility = AssetVisibility.MasterOnly };
        var state = Fixture(d, v2, hidden, draft, legacy, high, original);
        state = With(state, At(state) with { VoxKnowledge = new([]) });
        foreach (var unavailable in new[] { d, hidden, draft, legacy, original })
            Assert.Equal("vox_definition_unavailable", VoxLearningRules.Prepare(state, Character, Learn(unavailable), true).Error);
        Assert.Equal("vox_learning_intelligence_insufficient", VoxLearningRules.Prepare(state, Character, Learn(high), true).Error);
        Assert.True(VoxLearningRules.Prepare(state, Character, Learn(v2), true).IsSuccess);
        var scoped = state with { Assets = state.Assets! with { Scopes = [new("s", 0, null, [new(d.Id, d.Version)])] } };
        Assert.True(VoxLearningRules.Prepare(scoped, Character, Learn(d), true).IsSuccess);
        Assert.Equal("vox_definition_unavailable", VoxLearningRules.Prepare(scoped, Character, Learn(v2), true).Error);
    }

    [Fact]
    public void RevisionsDoNotReplaceKnowledgeOrChargeAnotherSlot()
    {
        var d = Definition(); var v2 = d with { Version = "v2" }; var other = Definition("other");
        var state = Fixture(d, v2, other);
        var portfolio = new VoxKnowledge([new(d.Id, d.Version)]);
        state = With(state, At(state) with { VoxKnowledge = portfolio });
        var revised = VoxLearningRules.Prepare(state, Character, Learn(v2) with { Action = SheetAction.ReviseVoxKnowledge }, true);
        Assert.True(revised.IsSuccess, revised.Error);
        Assert.Equal(new DefinitionPin(v2.Id, v2.Version), Assert.Single(revised.Value!.VoxKnowledge!.Learned));
        Assert.Equal(new DefinitionPin(d.Id, d.Version), Assert.Single(portfolio.Learned));
        Assert.Equal("vox_revision_unavailable", VoxLearningRules.Prepare(state, Character, Learn(other) with { Action = SheetAction.ReviseVoxKnowledge }, true).Error);
        var changedGrade = state with { Assets = new(new(Manifestations: [d, v2 with { VoxGrade = 1 }])) };
        Assert.Equal("vox_revision_unavailable", VoxLearningRules.Prepare(changedGrade, Character, Learn(v2) with { Action = SheetAction.ReviseVoxKnowledge }, true).Error);
    }

    [Fact]
    public void ProjectionAndSerializationDoNotRevealOthersOrOriginalResearch()
    {
        var d = Definition(); var state = Fixture(d);
        var sheet = At(state) with { VoxKnowledge = new([new(d.Id, d.Version)], new(Character, new("secret-original", "v1"), "secret-mastery", "secret-study")) };
        state = With(state, sheet);
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.True(VoxLearningRules.SameKnowledge(sheet.VoxKnowledge, restored.VoxKnowledge));
        var own = AccessPolicy.Project(state, Owner)!;
        Assert.Equal(5, own.Characters.Single(c => c.Id == Character).Sheet!.Vox!.Slots);
        Assert.Equal(d.Id, Assert.Single(own.Characters.Single(c => c.Id == Character).Sheet!.Vox!.Learned).Id);
        Assert.Null(AccessPolicy.Project(state, Other)!.Characters.Single(c => c.Id == Character).Sheet);
        Assert.DoesNotContain("secret-study", JsonSerializer.Serialize(own));
        Assert.DoesNotContain("secret-original", JsonSerializer.Serialize(own));
        Assert.False(VoxLearningRules.SameKnowledge(sheet.VoxKnowledge, null));
        Assert.True(SheetRules.Validate(restored).IsSuccess);
    }
}
