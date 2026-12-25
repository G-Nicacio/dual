using Dualidade.Domain;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateMechanicalEvaluationTests;

namespace Dualidade.Tests;

public sealed class CandidatePowerIndexTests
{
    [Fact]
    public void ScoreIsParametricAndCanCompareOnlyTheSameExperimentalMechanism()
    {
        var first = Score(Profile(), Metric(10, 20));
        var second = Score(Profile(), Metric(20, 20));
        Assert.True(first.Experimental);
        Assert.True(first.CompleteCoverage);
        Assert.Equal(37.5m, first.Score);
        Assert.Equal(50m, second.Score);
        var comparison = CandidatePowerIndex.Compare(first, second);
        Assert.True(comparison.Comparable);
        Assert.Equal(12.5m, comparison.Difference);
        var profile = Profile();
        var changed = Score(profile with { Metrics = [profile.Metrics[0] with { Weight = 2 }, profile.Metrics[1]] }, Metric(20, 20));
        Assert.False(CandidatePowerIndex.Compare(first, changed).Comparable);
    }

    [Fact]
    public void MissingCoverageIsSeparateFromZeroAndBlocksRanking()
    {
        var profile = Profile();
        var missing = Score(profile, [Metric(10, 20)[0]]);
        Assert.Equal(.5m, missing.Coverage);
        Assert.Null(missing.Score);
        Assert.Contains("power_index_coverage_insufficient", missing.Diagnostics);
        var provisional = Score(profile with { MinimumCoverage = .5m }, [Metric(10, 20)[0]]);
        Assert.Equal(25m, provisional.Score);
        Assert.False(CandidatePowerIndex.Compare(provisional, provisional).Comparable);
        var zero = Score(profile, Metric(0, 0));
        Assert.Equal(0m, zero.Score);
        Assert.Equal(1m, zero.Coverage);
    }

    [Fact]
    public void ResurrectionContextAndDifferentCampaignRevisionCannotBeCompared()
    {
        var regular = Score(Profile(), Metric(10, 20));
        var special = Score(Profile() with { Context = PowerIndexContext.Resurgence }, Metric(10, 20));
        Assert.Equal("power_index_profile_or_context_differs", CandidatePowerIndex.Compare(regular, special).Diagnostic);
        var later = CandidatePowerIndex.Evaluate(regular.Subject with { CampaignRevision = 2 }, Profile(), Metric(10, 20)).Value!;
        Assert.Equal("power_index_campaign_snapshot_differs", CandidatePowerIndex.Compare(regular, later).Diagnostic);
        var changed = Metric(10, 20);
        changed[0] = changed[0] with { Metric = changed[0].Metric with { Reference = Reference() with { Version = "v2" } } };
        Assert.False(CandidatePowerIndex.Compare(regular, Score(Profile(), changed)).Comparable);
    }

    [Fact]
    public void DisclosureGrantsOnlyTheExactAggregateToTheIntendedViewer()
    {
        var assessed = Score(Profile(), Metric(10, 20));
        var viewer = new Guid("00000000-0000-0000-0000-000000000006");
        var grant = new VerifiedPowerIndexDisclosure(viewer, assessed.Subject, assessed.ProfileFingerprint);
        Assert.Equal("power_index_disclosure_not_authorized", CandidatePowerIndex.DiscloseAggregate(assessed, viewer, null).Error);
        Assert.Equal("power_index_disclosure_not_authorized", CandidatePowerIndex.DiscloseAggregate(assessed, Guid.NewGuid(), grant).Error);
        var released = CandidatePowerIndex.DiscloseAggregate(assessed, viewer, grant);
        Assert.True(released.IsSuccess, released.Error);
        Assert.Equal(assessed.Score!.Value, released.Value!.Score);
        Assert.True(released.Value.Experimental);
        var incomplete = Score(Profile(), [Metric(10, 20)[0]]);
        Assert.Equal("power_index_disclosure_coverage_insufficient", CandidatePowerIndex.DiscloseAggregate(incomplete, viewer, grant).Error);
    }

    [Fact]
    public void ExtensionAllowsRuleAuthorityWithoutInventingAnUnknownScore()
    {
        var basis = Profile();
        var extra = new MetricWeight(new("rules.authority", Reference()), "fixture", EvaluationDimension.RulesAuthority,
            "rule-override-capacity", 1, 10);
        var matrix = basis with { Metrics = [.. basis.Metrics, extra] };
        var missing = Score(matrix, Metric(10, 20));
        Assert.Contains("RulesAuthority/rules.authority:Missing", missing.Diagnostics);
        Assert.Null(missing.Score);
        var present = Score(matrix, [.. Metric(10, 20), new(EvaluationDimension.RulesAuthority,
            new("rules.authority", "fixture", Reference(), 5, MetricCoverage.Complete, "synthetic"))]);
        Assert.True(present.CompleteCoverage);
        Assert.NotNull(present.Score);
    }

    // D09-206 e Q09-19: saber ou jogar melhor não é poder mecânico. A lista fixa obriga quem criar dimensão nova a passar por aqui.
    [Fact]
    public void KnowledgeAndTacticsAreNotDimensionsAndLearnedVoxDoesNotMoveTheScore()
    {
        Assert.Equal(["Offense", "Accuracy", "Defense", "Sustainability", "Movement", "Control", "Support", "Utility", "Versatility",
            "ActionEconomy", "Development", "Disruption", "Reliability", "SelfAuthority", "OtherCharacterAuthority", "EnvironmentAuthority",
            "RulesAuthority"], Enum.GetNames<EvaluationDimension>());
        var build = Preview();
        var informed = build with
        {
            Capabilities = build.Capabilities with { Knowledge = new([new("fixture-known-a", "1"), new("fixture-known-b", "1")]) }
        };
        Assert.NotEqual(build.Capabilities.Knowledge, informed.Capabilities.Knowledge);
        var before = Measured(build);
        Assert.NotEqual(0m, before.Score);
        Assert.Equal(before.Score, Measured(informed).Score);
        Assert.Equal(before.Dimensions, Measured(informed).Dimensions);
    }

    private static PowerIndexAssessment Measured(CandidateBuildPreview build) => Score(Profile(),
        [new(EvaluationDimension.Offense, Measure(CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 11), Scenario(22)), "attack.expected")),
         new(EvaluationDimension.Defense, Measure(CandidateMechanicalEvaluation.Defense(build,
             new(Reference(), ArmorKind.None, AttackerAccuracy: 2, IncomingDamage: [new(DamageType.Physical, 11)])), "defense.hp-max"))]);

    private static PowerIndexProfile Profile() => new("experimental-direct", "v1", "synthetic-ref-1",
        PowerIndexContext.Conventional,
        [new(new("attack.expected", Reference()), "hp", EvaluationDimension.Offense, "damage", 1, 40),
         new(new("defense.hp-max", Reference()), "hp", EvaluationDimension.Defense, "health", 1, 40)], 1, 100);

    private static DimensionMetric[] Metric(decimal attack, decimal defense) =>
        [new(EvaluationDimension.Offense, new("attack.expected", "hp", Reference(), attack, MetricCoverage.Complete, "v1")),
         new(EvaluationDimension.Defense, new("defense.hp-max", "hp", Reference(), defense, MetricCoverage.Complete, "v1"))];

    private static PowerIndexAssessment Score(PowerIndexProfile profile, DimensionMetric[] metrics)
    {
        var result = CandidatePowerIndex.Evaluate(new(new Guid("00000000-0000-0000-0000-000000000001"), 1, "fixture"),
            profile, metrics);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<PowerIndexAssessment>(result.Value);
    }
}
