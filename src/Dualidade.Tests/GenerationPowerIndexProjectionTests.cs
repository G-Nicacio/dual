using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateMechanicalEvaluationTests;

namespace Dualidade.Tests;

public sealed class GenerationPowerIndexProjectionTests
{
    private static readonly Guid Gm = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();
    private static readonly Guid Character = Guid.NewGuid();
    private static readonly Guid Hidden = Guid.NewGuid();

    private static CampaignState State() => new(Guid.NewGuid(), "Fixture", 7,
        [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player), new(Other, CampaignRole.Player)],
        [new(Character, "Own", "", "", "SECRET", false, null, Sheet: SheetRules.Create()),
         new(Hidden, "Other", "", "", "SECRET", true, null, Sheet: SheetRules.Create())],
        [new(Character, Player, true)], [new(Character, Other)], [], [], [], [], []);

    internal static PowerIndexAssessment Assessment(CampaignState state, Guid? character = null, bool partial = false,
        PowerIndexContext context = PowerIndexContext.Conventional)
    {
        var profile = new PowerIndexProfile("fixture", "1", "synthetic", context,
            [new(new("attack.expected", Reference()), "hp", EvaluationDimension.Offense, "damage", 1, 100),
             new(new("defense.hp-max", Reference()), "hp", EvaluationDimension.Defense, "health", 1, 100)], .5m, 100);
        var metrics = new List<DimensionMetric> { new(EvaluationDimension.Offense,
            new("attack.expected", "hp", Reference(), 80, MetricCoverage.Complete, "SECRET_SOURCE")) };
        if (!partial)
            metrics.Add(new(EvaluationDimension.Defense, new("defense.hp-max", "hp", Reference(), 20, MetricCoverage.Complete, "SECRET_SOURCE")));
        var result = CandidatePowerIndex.Evaluate(new(state.Id, state.Revision, (character ?? Character).ToString("D")), profile, metrics);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private sealed class Source(PowerIndexAssessment assessment) : IGenerationPowerIndexSource
    {
        public VerifiedPowerIndexDisclosure? Grant { get; set; }
        public int Evaluations { get; private set; }
        public int GrantReads { get; private set; }
        public VerifiedPowerIndexDisclosure? FindDisclosure(CampaignState state, Guid viewer, Guid character, string profileFingerprint)
        {
            GrantReads++;
            return Grant;
        }
        public Result<PowerIndexAssessment> Evaluate(CampaignState state, CharacterRecord character, string profileFingerprint, PowerIndexContext context)
        {
            Evaluations++;
            return Result<PowerIndexAssessment>.Success(assessment);
        }
    }

    [Fact]
    public void MasterGetsDetailsButPlayersCannotUseMasterProjection()
    {
        var state = State();
        var assessment = Assessment(state);
        var source = new Source(assessment);
        Assert.Equal("not_found", GenerationPowerIndexProjection.MasterDetail(state, Player, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal("not_found", GenerationPowerIndexProjection.MasterDetail(state, Guid.NewGuid(), Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal(0, source.Evaluations);
        Assert.Same(assessment, GenerationPowerIndexProjection.MasterDetail(state, Gm, Character, assessment.ProfileFingerprint, assessment.Context, source).Value);
        Assert.Equal(1, source.Evaluations);
    }

    [Fact]
    public void OwnAssignmentWithoutExplicitGrantDoesNotEvaluate()
    {
        var state = State();
        var assessment = Assessment(state);
        var source = new Source(assessment);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Player, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal(1, source.GrantReads);
        Assert.Equal(0, source.Evaluations);
    }

    [Fact]
    public void VisibilityAndForgedScopeNeverAuthorizeAnotherCharacter()
    {
        var state = State();
        var assessment = Assessment(state);
        var source = new Source(assessment) { Grant = new(Other, assessment.Subject, assessment.ProfileFingerprint) };
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Other, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Player, Hidden, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Guid.NewGuid(), Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal(0, source.GrantReads);
        Assert.Equal(0, source.Evaluations);
    }

    [Fact]
    public void ExactGrantReleasesOnlyAllowlistedAggregate()
    {
        var state = State();
        var assessment = Assessment(state);
        var source = new Source(assessment) { Grant = new(Player, assessment.Subject, assessment.ProfileFingerprint) };
        var result = GenerationPowerIndexProjection.PlayerSummary(state, Player, Character, assessment.ProfileFingerprint, assessment.Context, source);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(50m, result.Value!.Score);
        var json = JsonSerializer.SerializeToElement(result.Value);
        Assert.Equal(new[] { "Coverage", "Experimental", "ProfileId", "ProfileVersion", "Score" }, json.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("SECRET", json.GetRawText());
        Assert.Equal(1, source.Evaluations);
    }

    [Fact]
    public void RevocationAndStaleGrantAreDeniedBeforeEvaluation()
    {
        var state = State();
        var assessment = Assessment(state);
        var source = new Source(assessment) { Grant = new(Player, assessment.Subject, assessment.ProfileFingerprint) };
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state with { Access = [] }, Player, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state with { Revision = state.Revision + 1 }, Player, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state with { Id = Guid.NewGuid() }, Player, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Player, Character, new string('A', 64), assessment.Context, source).Error);
        Assert.Equal(0, source.Evaluations);
    }

    [Fact]
    public void PartialScoreRemainsPrivateEvenWithGrant()
    {
        var state = State();
        var assessment = Assessment(state, partial: true);
        var source = new Source(assessment) { Grant = new(Player, assessment.Subject, assessment.ProfileFingerprint) };
        Assert.NotNull(assessment.Score);
        Assert.False(assessment.CompleteCoverage);
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Player, Character, assessment.ProfileFingerprint, assessment.Context, source).Error);
        Assert.Same(assessment, GenerationPowerIndexProjection.MasterDetail(state, Gm, Character, assessment.ProfileFingerprint, assessment.Context, source).Value);
    }

    [Fact]
    public void SourceCannotReturnDifferentSubjectOrContext()
    {
        var state = State();
        var expected = Assessment(state);
        var wrong = Assessment(state, Hidden);
        var source = new Source(wrong) { Grant = new(Player, expected.Subject, expected.ProfileFingerprint) };
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Player, Character, expected.ProfileFingerprint, expected.Context, source).Error);
        Assert.Equal("power_index_snapshot_mismatch", GenerationPowerIndexProjection.MasterDetail(state, Gm, Character, expected.ProfileFingerprint, expected.Context, source).Error);
        var correct = new Source(expected) { Grant = new(Player, expected.Subject, expected.ProfileFingerprint) };
        Assert.Equal("not_found", GenerationPowerIndexProjection.PlayerSummary(state, Player, Character, expected.ProfileFingerprint, PowerIndexContext.Resurgence, correct).Error);
    }
}
