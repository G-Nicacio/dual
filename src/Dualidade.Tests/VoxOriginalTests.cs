using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxOriginalTests
{
    private static readonly Guid Creator = Guid.NewGuid(), Other = Guid.NewGuid(), Gm = Guid.NewGuid(), Player = Guid.NewGuid();

    private static ManifestationDefinition Original(string id = "original", string mastery = "original-mastery") =>
        VoxLearningTests.Definition(id) with
        {
            Category = ManifestationCategory.VoxZero,
            VoxGrade = null,
            VoxOriginalCreatorId = Creator,
            Visibility = AssetVisibility.MasterOnly,
            Access = new([], MasteryId: mastery)
        };

    private static SheetState Apex() => SheetRules.Create() with
    {
        Level = 10,
        HistoricalClass = CharacterClass.Supernatural,
        Attributes = SheetRules.Create().Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = 1000 } : a).ToArray(),
        Masteries = [new("vox", 5, 0)],
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
        VoxKnowledge = new(Enumerable.Range(0, 28).Select(i => new DefinitionPin($"known-{i}", "v1")).ToArray())
    };

    private static CampaignState Fixture(params ManifestationDefinition[] definitions) => new(Guid.NewGuid(), "Fixture", 1,
        [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
        [new(Creator, "A", "", "", "", true, null, Sheet: Apex()), new(Other, "B", "", "", "", true, null, Sheet: Apex())],
        [new(Creator, Player, true)], [], [], [], [], [], [], Assets: new(new(Manifestations: definitions)));

    private static SheetChange Register(ManifestationDefinition definition) => new(SheetAction.RegisterVoxOriginal,
        Reason: "Pesquisa original confirmada", VoxDefinition: new(definition.Id, definition.Version));

    private static CampaignState With(CampaignState state, SheetState sheet) => state with
    {
        Characters = state.Characters.Select(c => c.Id == Creator ? c with { Sheet = sheet } : c).ToList()
    };

    [Fact]
    public void OriginalIsPermanentIndependentAndReservedEvenWithAllSlotsOccupied()
    {
        var d = Original(); var alternative = Original("alternative", "alternative-mastery"); var state = Fixture(d, alternative);
        var initial = state.Characters[0].Sheet!;
        var prepared = VoxLearningRules.Prepare(state, Creator, Register(d), true);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Null(initial.VoxKnowledge!.Original);
        var next = prepared.Value!;
        Assert.Equal(initial.VoxKnowledge!.Learned, next.VoxKnowledge!.Learned);
        Assert.Equal(28, VoxLearningRules.Project(next)!.Slots);
        Assert.Equal(d.Access.MasteryId, next.VoxKnowledge!.Original!.MasteryId);
        Assert.Equal(initial.Masteries, next.Masteries);
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(next))!;
        Assert.True(VoxLearningRules.SameKnowledge(next.VoxKnowledge, restored.VoxKnowledge));
        Assert.False(VoxLearningRules.SameKnowledge(initial.VoxKnowledge, restored.VoxKnowledge));
        state = With(state, restored);
        Assert.Equal("vox_original_already_registered", VoxLearningRules.Prepare(state, Creator, Register(alternative), true).Error);
        Assert.Equal("vox_original_already_registered", VoxLearningRules.Prepare(state, Creator, Register(d), true).Error);
        var gmView = AccessPolicy.Project(state, Gm)!;
        Assert.Equal(d.Id, gmView.Characters.Single(c => c.Id == Creator).Sheet!.Vox!.Original!.Definition.Id);
        var playerView = AccessPolicy.Project(state, Player)!;
        Assert.Null(playerView.Characters.Single(c => c.Id == Creator).Sheet!.Vox!.Original);
        Assert.DoesNotContain("Pesquisa original confirmada", JsonSerializer.Serialize(playerView));
        Assert.DoesNotContain(d.Access.MasteryId!, JsonSerializer.Serialize(playerView));
    }

    [Fact]
    public void OriginalRejectsPlayerOtherCreatorSmuggledFieldsAndUnapprovedDraft()
    {
        var d = Original(); var state = Fixture(d);
        Assert.Equal("forbidden", VoxLearningRules.Prepare(state, Creator, Register(d), false).Error);
        Assert.Equal("invalid_vox_original", VoxLearningRules.Prepare(state, Other, Register(d), true).Error);
        Assert.Equal("invalid_vox_learning_command", VoxLearningRules.Prepare(state, Creator, Register(d) with { CurrentEnergy = 100 }, true).Error);
        Assert.Equal("invalid_vox_learning_command", VoxLearningRules.Prepare(state, Creator, Register(d) with { Reason = " " }, true).Error);
        Assert.Equal("invalid_vox_original", VoxLearningRules.Prepare(Fixture(d with { Verified = false }), Creator, Register(d), true).Error);
        Assert.Equal("vox_definition_unavailable", VoxLearningRules.Prepare(state, Creator, Register(d) with { Action = SheetAction.LearnVox }, true).Error);
        Assert.Equal("vox_campaign_context_required", SheetRules.Change(Apex(), Register(d), true, [], null).Error);
    }

    [Fact]
    public void RequirementsAreRevalidatedInCampaignAndRevisionMustBeCurrent()
    {
        var d = Original(); var v2 = d with { Version = "v2" }; var state = Fixture(d, v2);
        Assert.Equal("invalid_vox_original", VoxLearningRules.Prepare(state, Creator, Register(d), true).Error);
        Assert.True(VoxLearningRules.Prepare(state, Creator, Register(v2), true).IsSuccess);
        var scoped = state with { Assets = state.Assets! with { Scopes = [new("scope", 0, null, [new(d.Id, d.Version)])] } };
        Assert.True(VoxLearningRules.Prepare(scoped, Creator, Register(d), true).IsSuccess);
        Assert.Equal("invalid_vox_original", VoxLearningRules.Prepare(scoped, Creator, Register(v2), true).Error);
        var low = Apex() with { Level = 9 };
        Assert.Equal("vox_original_requirements_unmet", VoxLearningRules.Prepare(With(state, low), Creator, Register(v2), true).Error);
        var novice = Apex() with { Masteries = [new("vox", 4, 0)] };
        Assert.Equal("vox_original_requirements_unmet", VoxLearningRules.Prepare(With(state, novice), Creator, Register(v2), true).Error);
    }

    [Fact]
    public void CatalogRejectsReassignmentSharedMasteryAndInheritanceFromOriginal()
    {
        var d = Original(); var catalog = new AssetCatalog(Manifestations: [d]);
        Assert.True(AssetCatalogRules.Import(new(), catalog).IsSuccess);
        Assert.True(AssetCatalogRules.Import(catalog, new(Manifestations: [d with { Version = "v2" }])).IsSuccess);
        Assert.Equal("invalid_vox_original_catalog", AssetCatalogRules.Import(catalog, new(Manifestations: [d with { Version = "v2", VoxOriginalCreatorId = Other }])).Error);
        Assert.Equal("invalid_vox_original_catalog", AssetCatalogRules.Import(catalog, new(Manifestations: [Original("copy")])).Error);
        Assert.Equal("invalid_vox_original_catalog", AssetCatalogRules.Import(new(), new(Manifestations: [Original(mastery: "vox")])).Error);
        var inherited = Original("derived", "derived-mastery") with { InheritsId = d.Id, InheritsVersion = d.Version, ExplicitOverrides = ["access"] };
        Assert.Equal("invalid_vox_original_catalog", AssetCatalogRules.Import(catalog, new(Manifestations: [inherited])).Error);
    }

    [Fact]
    public void CampaignRejectsAnAlreadyReservedIdentityAndSharedMasteryCatalog()
    {
        var d = Original(); var state = Fixture(d);
        var duplicate = state.Characters[1] with { Sheet = Apex() with { VoxKnowledge = new([], new(Creator, new(d.Id, d.Version), d.Access.MasteryId!, "legacy")) } };
        state = state with { Characters = [state.Characters[0], duplicate] };
        Assert.Equal("vox_original_identity_conflict", VoxLearningRules.Prepare(state, Creator, Register(d), true).Error);
        state = Fixture(d) with { MasteryCatalog = [new(d.Access.MasteryId!, "Collision", false)] };
        Assert.Equal("vox_original_identity_conflict", VoxLearningRules.Prepare(state, Creator, Register(d), true).Error);
    }

    [Fact]
    public void NeitherRegisteredNorLegacyOriginalCanUseGenericActivation()
    {
        var d = Original() with { Access = new([], MasteryId: "original-mastery", Eligible: true) };
        foreach (var definition in new[] { d, d with { VoxOriginalCreatorId = null } })
        {
            var state = Fixture(definition);
            state = state with { Assets = state.Assets! with { Scopes = [new("scope", 0, null, [new(definition.Id, definition.Version)])] } };
            var before = JsonSerializer.Serialize(state);
            var cast = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.RecordManifestation, Reason: "Fixture",
                CharacterId: Creator, DefinitionId: definition.Id, DefinitionVersion: definition.Version, ScopeId: "scope"));
            Assert.Equal("vox_executor_pending", cast.Error);
            Assert.Equal(before, JsonSerializer.Serialize(state));
        }
    }

}
