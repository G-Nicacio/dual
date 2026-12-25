using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ReviewedVoxStudyTests
{
    private static readonly Guid Character = Guid.NewGuid(), Master = Guid.NewGuid();

    private static CampaignState Fixture(int level, int rank, int known, string[] acquired, string? revoked = null, bool legacy = false)
    {
        var definitions = ReviewedVoxStudy.Definitions();
        var sheet = SheetRules.Create() with
        {
            Level = level,
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
            Masteries = [new("vox", rank, 0)],
            Talents = definitions.Where(d => acquired.Contains(d.Id)).Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray(),
            VoxKnowledge = new(Enumerable.Range(0, known).Select(i => new DefinitionPin($"known-{i}", "v1")).ToArray())
        };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 1, [new(Master, CampaignRole.GameMaster)],
            [new(Character, "A", "", "", "", true, null, Sheet: sheet)], [], [], [], [], [], [], [],
            TalentCatalog: definitions, TalentExecutorAuthorizations: [], TalentRevisionHistory: [],
            Assets: new(new(Manifestations: [VoxLearningTests.Definition()])));
        foreach (var definition in definitions)
        {
            var result = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Master, "fixture", definition.Id != revoked);
            Assert.True(result.IsSuccess, result.Error);
            state = result.Value!;
        }
        return legacy ? state with { TalentExecutorAuthorizations = null } : state;
    }

    private static SheetState At(CampaignState state) => state.Characters.Single().Sheet!;
    private static string[] All => ["CJ01", "CJ02", "CJ03", "CJ04"];
    private static SheetChange Learn() => new(SheetAction.LearnVox, Reason: "Estudo confirmado", VoxDefinition: new("test-trick", "v1"));

    [Theory]
    [InlineData(1, 0, 5)]
    [InlineData(1, 4, 10)]
    [InlineData(10, 3, 23)]
    [InlineData(10, 5, 28)]
    public void AuthorizedStudyAddsTenSlotsWithoutChangingConventionalCapacity(int level, int rank, int baseline)
    {
        var state = Fixture(level, rank, 0, All);
        var sheet = At(state);
        Assert.Equal(baseline, VoxRules.LearningSlots(sheet).Value);
        Assert.Equal(baseline + 10, VoxRules.LearningSlots(sheet, state).Value);
        Assert.Equal(baseline + 10, VoxLearningRules.Project(sheet, campaign: state)!.Slots);
        Assert.Empty(sheet.VoxKnowledge!.Learned);
    }

    [Theory]
    [InlineData("CJ01", 5, 0)]
    [InlineData("CJ02", 7, 3)]
    [InlineData("CJ03", 10, 0)]
    [InlineData("CJ04", 10, 3)]
    public void RevocationRechecksCompleteAuthorizationChain(string revoked, int slots, int research)
    {
        var state = Fixture(1, 0, 0, All, revoked);
        var sheet = At(state);
        Assert.Equal(slots, VoxRules.LearningSlots(sheet, state).Value);
        Assert.Equal(research, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.VoxResearch, "knowledge"));
    }

    [Fact]
    public void LearningBeyondConventionalLimitRemainsExplicitAndDoesNotGrantVoxZero()
    {
        var state = Fixture(10, 5, 37, All);
        var sheet = At(state);
        Assert.Equal("forbidden", VoxLearningRules.Prepare(state, Character, Learn(), false).Error);
        Assert.Equal("vox_slots_full", VoxRules.PrepareLearning(sheet, sheet.VoxKnowledge, VoxLearningTests.Definition()).Error);
        var learned = VoxLearningRules.Prepare(state, Character, Learn(), true);
        Assert.True(learned.IsSuccess, learned.Error);
        var updated = learned.Value!;
        var portfolio = updated.VoxKnowledge!;
        Assert.Equal(38, portfolio.Learned.Length);
        Assert.Null(portfolio.Original);
        Assert.True(VoxRules.ValidKnowledge(portfolio));
        Assert.Equal(37, sheet.VoxKnowledge!.Learned.Length);
        var next = VoxLearningTests.Definition("another");
        Assert.Equal("vox_slots_full", VoxRules.PrepareLearning(updated, portfolio, next, state).Error);
        Assert.False(VoxRules.ValidKnowledge(portfolio with { Learned = [.. portfolio.Learned, new("another", "v1")] }));
        var revoked = Fixture(10, 5, 38, All, "CJ01");
        Assert.Equal(28, VoxLearningRules.Project(At(revoked), campaign: revoked)!.Slots);
        Assert.Equal(38, At(revoked).VoxKnowledge!.Learned.Length);
        Assert.Equal("vox_slots_full", VoxLearningRules.Prepare(revoked, Character, Learn(), true).Error);
    }

    [Fact]
    public void ResearchIsContextualAndDoesNotGrantUnconditionalKnowledgeOrRacialAccess()
    {
        var state = Fixture(1, 0, 0, All);
        var sheet = At(state);
        Assert.Equal(3m, CombatMath.Skill(sheet, "knowledge", state, ReviewedCheckContext.VoxResearch));
        Assert.Equal(0m, CombatMath.Skill(sheet, "knowledge", state));
        Assert.Equal(0m, CombatMath.Skill(sheet, "investigation", state, ReviewedCheckContext.VoxResearch));
        Assert.Equal(3, Assert.Single(ReviewedStarterTalents.ContextualBonuses(state, sheet)!).Bonus);
        var unknown = sheet with { RacialIdentity = null };
        Assert.Equal(5, VoxRules.LearningSlots(unknown, state).Value);
        Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, unknown, ReviewedCheckContext.VoxResearch, "knowledge"));
        Assert.Null(ReviewedStarterTalents.ContextualBonuses(state, unknown));
        var legacy = Fixture(1, 0, 0, All, legacy: true);
        Assert.Equal(5, VoxRules.LearningSlots(At(legacy), legacy).Value);
        var missing = Fixture(1, 0, 0, ["CJ02", "CJ03", "CJ04"]);
        Assert.Equal(5, VoxRules.LearningSlots(At(missing), missing).Value);
    }

    [Fact]
    public void ExactDefinitionsRemainOutsideAutomaticGeneration()
    {
        var state = Fixture(1, 0, 0, All);
        foreach (var definition in ReviewedVoxStudy.Definitions())
        {
            Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
            Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Description = "changed" }).IsSuccess);
            Assert.DoesNotContain(ReviewedStarterTalents.Definitions(), d => d.Id == definition.Id);
            Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == definition.Id);
        }
    }
}
