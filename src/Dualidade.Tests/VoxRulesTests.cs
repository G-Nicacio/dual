using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxRulesTests
{
    private static readonly Guid Creator = Guid.Parse("00000000-0000-4000-8000-000000000021");
    private static SheetState Sheet(int level = 10, decimal intelligence = 1000, int rank = 5)
    {
        var sheet = SheetRules.Create();
        return sheet with
        {
            Level = level,
            Attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = intelligence } : a).ToArray(),
            Masteries = [new("vox", rank, 0)],
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture")
        };
    }
    private static ManifestationDefinition Conventional(int grade = 9, string id = "fixture-vox") => new(id, "test-1", "Fixture", "Fixture", "Fixture",
        ManifestationCategory.Vox, new(EntityKind.Character), new([], MasteryId: "vox"),
        new(ActivationKind.Active, Recitation: "Texto sintético"), new(), new(), [], "fixture", Verified: true, VoxGrade: grade);
    private static ManifestationDefinition Original() => Conventional() with
    {
        Id = "fixture-original",
        Category = ManifestationCategory.VoxZero,
        VoxGrade = null,
        VoxOriginalCreatorId = Creator,
        Access = new([], MasteryId: "fixture-original-mastery")
    };
    private static VoxKnowledge Full(int count) => new(Enumerable.Range(0, count).Select(i => new DefinitionPin($"fixture-{i}", "test-1")).ToArray());

    [Theory]
    [InlineData(1, 0, 5)]
    [InlineData(1, 4, 10)]
    [InlineData(10, 3, 23)]
    [InlineData(10, 4, 28)]
    [InlineData(10, 5, 28)]
    public void ExpertSlotsAreCumulativeNotRepeated(int level, int rank, int expected) =>
        Assert.Equal(expected, VoxRules.LearningSlots(Sheet(level, rank: rank)).Value);

    [Fact]
    public void TrickAndGradeZeroAreSeparateFromOriginalAndLegacyHasNoInferredGrade()
    {
        var trick = Conventional(0);
        Assert.Equal(0m, VoxRules.Baseline(0).Value!.ReferenceEnergy);
        Assert.Equal(900m, VoxRules.Baseline(9).Value!.LearningIntelligence);
        Assert.False(VoxRules.Baseline(10).IsSuccess);
        Assert.False(AssetCatalogRules.ValidManifestation(Original() with { VoxGrade = 0 }));
        Assert.False(AssetCatalogRules.ValidManifestation(Original() with { Visibility = AssetVisibility.Campaign }));
        Assert.False(AssetCatalogRules.ValidManifestation(trick with { VoxGrade = 10 }));
        Assert.False(AssetCatalogRules.ValidManifestation(trick with { VoxOriginalCreatorId = Creator }));
        Assert.True(AssetCatalogRules.ValidManifestation(trick with { VoxGrade = null }));
        Assert.False(VoxRules.PrepareLearning(Sheet(), new([]), trick with { VoxGrade = null }).IsSuccess);
        Assert.False(VoxRules.PrepareLearning(Sheet(), new([]), Original()).IsSuccess);
        Assert.False(VoxRules.PrepareLearning(Sheet(), new([]), trick with { Verified = false }).IsSuccess);
    }

    [Fact]
    public void LearningConsumesOneSlotAndHasNoReplacementOrAutomaticLegacyInference()
    {
        var original = Full(4);
        var snapshot = JsonSerializer.Serialize(original);
        var sheet = Sheet(1, rank: 0);
        var learned = VoxRules.PrepareLearning(sheet, original, Conventional(0));
        Assert.True(learned.IsSuccess, learned.Error);
        var portfolio = learned.Value!;
        Assert.Equal(5, portfolio.Learned.Length);
        Assert.Equal(original.Learned, portfolio.Learned.Take(4).ToArray());
        Assert.Equal("vox_slots_full", VoxRules.PrepareLearning(sheet, learned.Value, Conventional(1, "another")).Error);
        Assert.Equal("vox_already_registered", VoxRules.PrepareLearning(sheet, learned.Value, Conventional(0)).Error);
        Assert.Equal("vox_knowledge_unconfirmed", VoxRules.PrepareLearning(sheet, null, Conventional(0)).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(original));
    }

    [Fact]
    public void MinimumIntelligenceChecksBaseAtLearningNotAtCasting()
    {
        var definition = Conventional();
        var low = Sheet(intelligence: 500) with { Modifiers = [new("buff", AttributeKind.Intelligence, ModifierLayer.Temporary, ModifierOperation.Add, 500)] };
        Assert.Equal("vox_learning_intelligence_insufficient", VoxRules.PrepareLearning(low, new([]), definition).Error);
        var learned = VoxRules.PrepareLearning(Sheet(intelligence: 900), new([]), definition);
        Assert.True(learned.IsSuccess, learned.Error);
        Assert.True(VoxRules.PrepareCast(low, learned.Value, definition, false).IsSuccess);
        Assert.True(VoxRules.PrepareCast(low, new([]), definition, true).IsSuccess);
        Assert.Equal("vox_recitation_required", VoxRules.PrepareCast(low, new([]), definition, false).Error);
        Assert.Equal("vox_knowledge_revision_pending", VoxRules.PrepareCast(low, learned.Value, definition with { Version = "test-2" }, false).Error);
    }

    [Theory]
    [InlineData(9, true, true, 3, 8, 150)]
    [InlineData(9, true, false, 3, 5, 100)]
    [InlineData(9, false, true, 3, 5, 100)]
    [InlineData(0, true, true, 1, 5, 100)]
    [InlineData(0, false, true, 1, 5, 100)]
    public void AmplificationRequiresLearnedNonTrickAndRecitation(int grade, bool known, bool recite, int dice, int bonus, int percent)
    {
        var definition = Conventional(grade);
        VoxKnowledge knowledge = known ? new([new(definition.Id, definition.Version)]) : new([]);
        var result = VoxRules.PrepareCast(Sheet(), knowledge, definition, recite);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(new VoxCastPreparation(known, recite, known && recite && grade != 0, 5, dice, bonus, percent / 100m), result.Value);
    }

    [Fact]
    public void TalentsHelpKnownVoxOnlyWhereTheyApply()
    {
        static TalentDefinition Talent(TalentEffectKind kind, decimal value) => new("fx-" + kind, "Talento " + kind, "Fixture", 1, 1, [], "Fixture", "fixture", "1", true, true, null, [new(kind, "Fixture", value)]);
        var talents = new[] { Talent(TalentEffectKind.VoxStrike, 2), Talent(TalentEffectKind.VoxRecited, 3) }; var actor = Guid.NewGuid();
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [], TalentCatalog: talents, TalentRevisionHistory: [], TalentExecutorAuthorizations: []);
        foreach (var t in talents) state = TalentExecutorRules.SetAuthorization(state, new(t.Id, t.Version), actor, "fixture", true).Value!;
        var sheet = Sheet() with { Talents = talents.Select(t => new TalentAcquisition(t.Id, t.Version, t.Cost, null, null, null, t.RestRecharge)).ToArray() };
        var strike = Conventional(3); strike = strike with { Targeting = strike.Targeting with { Resolution = ResolutionKind.Attack, Area = "" } }; var area = strike with { Targeting = strike.Targeting with { Area = "raio 3 m" } }; var save = strike with { Targeting = strike.Targeting with { Resolution = ResolutionKind.Save } };
        VoxKnowledge known = new([new(strike.Id, strike.Version)]);
        decimal Gain(ManifestationDefinition d, bool recite, VoxKnowledge knowledge) => VoxRules.PrepareCast(sheet, knowledge, d, recite, state).Value!.AccuracyBonus - VoxRules.PrepareCast(sheet, knowledge, d, recite).Value!.AccuracyBonus;
        Assert.Equal((2m, 5m, 0m, 3m, 0m, 3m), (Gain(strike, false, known), Gain(strike, true, known), Gain(area, false, known), Gain(area, true, known), Gain(save, false, known), Gain(save, true, known)));
        // Lido na hora, sem conhecer: os dois talentos pedem Vox conhecido.
        Assert.Equal(0, Gain(strike, true, new([])));
    }

    [Fact]
    public void CastRechecksCurrentRacialCompatibilityAndDoesNotInferRecitationText()
    {
        var definition = Conventional();
        var knowledge = new VoxKnowledge([new(definition.Id, definition.Version)]);
        var hybrid = Sheet() with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "fixture"), ConventionalAscensionActive = true, AscensionUsage = new(0) };
        Assert.Equal("vox_racial_access_unavailable", VoxRules.PrepareCast(hybrid, knowledge, definition, false).Error);
        Assert.True(VoxRules.PrepareCast(hybrid with { ConventionalAscensionActive = false }, knowledge, definition, false).IsSuccess);
        Assert.True(VoxRules.PrepareCast(hybrid with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Assimilation, "fixture"), ConventionalAscensionActive = null, AscensionUsage = null }, knowledge, definition, false).IsSuccess);
        Assert.Equal("vox_recitation_unavailable", VoxRules.PrepareCast(Sheet(), new([]), definition with { Activation = new(ActivationKind.Active) }, true).Error);
    }

    [Fact]
    public void OriginalRequiresApexMasteryBaseIntelligenceResearchAndCreatorBinding()
    {
        var definition = Original();
        var full = Full(28);
        Result<VoxKnowledge> Prepare(SheetState sheet, VoxKnowledge? knowledge = null, string research = "Pesquisa aprovada") =>
            VoxRules.PrepareOriginal(sheet, knowledge ?? full, Creator, definition, "fixture-original-mastery", research);
        Assert.False(Prepare(Sheet(level: 9)).IsSuccess);
        Assert.False(Prepare(Sheet(rank: 4)).IsSuccess);
        Assert.False(Prepare(Sheet(intelligence: 999)).IsSuccess);
        Assert.False(Prepare(Sheet(), research: " ").IsSuccess);
        Assert.False(VoxRules.PrepareOriginal(Sheet(), full, Guid.NewGuid(), definition, "fixture-original-mastery", "Pesquisa").IsSuccess);
        Assert.False(VoxRules.PrepareOriginal(Sheet(), full, Creator, definition, "vox", "Pesquisa").IsSuccess);
        var success = Prepare(Sheet());
        Assert.True(success.IsSuccess, success.Error);
        var portfolio = success.Value!;
        Assert.Equal(28, portfolio.Learned.Length);
        Assert.Equal(Creator, portfolio.Original!.CreatorId);
        Assert.Equal("vox_original_already_registered", Prepare(Sheet(), success.Value).Error);
        Assert.Null(full.Original);
        Assert.False(VoxRules.PrepareCast(Sheet(), success.Value, definition, false).IsSuccess);
    }
}
