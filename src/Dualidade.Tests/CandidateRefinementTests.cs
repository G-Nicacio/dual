using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateMechanicalEvaluationTests;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateRefinementTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(.05)]
    public void LimitedSearchFindsLegitimateAlternativeAndReplaysWithCanonicalMoveOrder(double temperature)
    {
        var original = Make(1);
        var stronger = Make(20);
        var weak = Make(.01m);
        CandidateRefinementMove[] moves =
        [
            Move("weaker", weak), Move("stronger", stronger), Move("original", original)
        ];
        var profile = CandidateUtilityTests.Profile("fixture", "attack.expected", EvaluationDimension.Offense, "hp", 50, temperature);
        var first = Search(original, profile, moves);
        var second = Search(original, profile, moves.Reverse().ToArray());
        Assert.Equal(RefinementOutcome.Improved, first.Outcome);
        Assert.Same(stronger, first.Candidate);
        Assert.Equal(first.Path, second.Path);
        Assert.Equal(first.Operations, second.Operations);
        Assert.Equal(first.Utility, second.Utility);
        Assert.Equal(original.Foundation.Attributes.Potential, first.Candidate!.Foundation.Attributes.Potential);
        Assert.Equal(original.Foundation.Attributes.EnergyStock, first.Candidate.Foundation.Attributes.EnergyStock);
    }

    [Fact]
    public void ExhaustionIsNotAnImpossibilityAndPreservesTheBestFound()
    {
        var baseline = Make(1);
        var improved = Make(20);
        var profile = CandidateUtilityTests.Profile("fixture", "attack.expected", EvaluationDimension.Offense, "hp", 50);
        var result = Search(baseline, profile, [Move("a-better", improved), Move("b", baseline)], limit: 1);
        Assert.Equal(RefinementOutcome.OperationLimit, result.Outcome);
        Assert.Equal(1, result.Operations);
        Assert.Same(improved, result.Candidate);
    }

    [Fact]
    public void RejectsTamperedPreviewsReplacedGeneticsAndBrokenOriginalLocks()
    {
        var baseline = Make(1, locked: true);
        var violates = Make(20, locked: false);
        var another = Make(20, candidateId: "another");
        var tampered = baseline with { Resources = baseline.Resources with { HpMaximum = 9_999 } };
        var result = Search(baseline, CandidateUtilityTests.Profile("fixture", "attack.expected", EvaluationDimension.Offense, "hp", 50),
            [Move("unlocked", violates), Move("another", another), Move("fabricated", tampered)]);
        Assert.Same(baseline, result.Candidate);
        Assert.Equal(RefinementOutcome.NoImprovementFound, result.Outcome);
        Assert.Equal(3, result.Diagnostics.Count);
    }

    [Fact]
    public void OriginalRecipeValidatorRemainsAHardConstraint()
    {
        var baseline = Make(1);
        var alternative = Make(20);
        var result = CandidateRefinement.Search(baseline,
            CandidateUtilityTests.Profile("fixture", "attack.expected", EvaluationDimension.Offense, "hp", 50),
            [Move("forbidden", alternative)], Evaluate, candidate => ReferenceEquals(candidate, baseline),
            CandidateAttributeGenerationTests.Seed(), "fixture", 0, 10);
        Assert.Equal(RefinementOutcome.NoImprovementFound, result.Outcome);
        Assert.Contains("forbidden:candidate_refinement_constraints_unmet", result.Diagnostics);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(.05)]
    public void LosingCoverageCannotPromoteAnAlternativeInTheSearch(double temperature)
    {
        var baseline = Make(1);
        var unknown = Make(20);
        var result = CandidateRefinement.Search(baseline, CandidateUtilityTests.CoverageRegressionProfile(temperature),
            [Move("unknown-defense", unknown)],
            candidate => CandidateUtilityTests.CoverageRegressionVector(ReferenceEquals(candidate, baseline)),
            _ => true, CandidateAttributeGenerationTests.Seed(), "fixture", 0, 10);
        Assert.Same(baseline, result.Candidate);
        Assert.Equal(.5m, result.Utility);
        Assert.Empty(result.Path);
        Assert.Equal(RefinementOutcome.ComparisonInconclusive, result.Outcome);
        Assert.Contains("unknown-defense:candidate_refinement_metrics_incomparable", result.Diagnostics);
    }

    [Fact]
    public void IncomparableAlternativeDoesNotEraseAProvenComparableImprovement()
    {
        var baseline = Make(1);
        var better = Make(20);
        var unknown = Make(.01m);
        var result = CandidateRefinement.Search(baseline, CandidateUtilityTests.CoverageRegressionProfile(),
            [Move("unknown-defense", unknown), Move("known-improvement", better)],
            candidate => CandidateUtilityTests.CoverageRegressionVector(!ReferenceEquals(candidate, unknown),
                offense: ReferenceEquals(candidate, better) ? 90 : 80),
            _ => true, CandidateAttributeGenerationTests.Seed(), "fixture", 0, 10);
        Assert.Same(better, result.Candidate);
        Assert.Equal(.55m, result.Utility);
        Assert.Equal(RefinementOutcome.Improved, result.Outcome);
        Assert.Contains("unknown-defense:candidate_refinement_metrics_incomparable", result.Diagnostics);
    }

    private static CandidateRefinementMove Move(string id, CandidateBuildPreview preview) =>
        new(id, RefinementChange.Attributes, _ => Result<CandidateBuildPreview>.Success(preview));

    private static CandidateRefinementResult Search(CandidateBuildPreview baseline, CandidateUtilityProfile profile,
        CandidateRefinementMove[] moves, int limit = 40) =>
        CandidateRefinement.Search(baseline, profile, moves, Evaluate, _ => true, CandidateAttributeGenerationTests.Seed(), "fixture", 0, limit);

    private static DimensionMetric[] Evaluate(CandidateBuildPreview build) =>
        CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 5), Scenario(22))
            .Select(metric => new DimensionMetric(EvaluationDimension.Offense, metric)).ToArray();

    internal static CandidateBuildPreview Make(decimal strengthWeight, bool locked = false, string candidateId = "npc")
    {
        var seed = CandidateAttributeGenerationTests.Seed();
        var request = new CandidateIdentityRequest(candidateId, RacialOrigin.Human, CharacterClass.Martial, 1);
        var preferences = new Dictionary<AttributeKind, AttributePreference>
        {
            [AttributeKind.Strength] = new(strengthWeight, Fixed: locked ? 20 : null, Locked: locked)
        };
        var attrs = CandidateAttributeGenerationTests.Value(CandidateAttributeGeneration.Build(request,
            new(1, FixedEnergyStock: 10_000, Attributes: preferences), seed, "fixture", 0));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attrs));
        var masteries = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(),
            CandidateMasteryGenerationTests.Authority() with { CandidateId = candidateId }, skills));
        var campaign = Campaign(Node("complete", 4));
        var talents = CandidateTalentGeneration.Build(masteries, new(), Context(campaign) with
        {
            CandidateId = candidateId,
            Evidence = Context(campaign).Evidence.Select(evidence => evidence.Gate == CatalogGate.EligibilityAndKnowledge
                ? evidence with { Context = VerifiedTalentContext.Scope(campaign, candidateId, "candidate-context") } : evidence).ToArray()
        });
        var foundation = Assert.IsType<CandidateFoundation>(CandidateFoundation.Bind(masteries, talents.Build!).Value);
        var equipment = CandidateEquipmentGenerationTests.Build(new([]),
            CandidateEquipmentGenerationTests.Authority() with { CandidateId = candidateId }, foundation);
        var preview = CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            CandidateCapabilityGenerationTests.Authority() with { CandidateId = candidateId }, seed, "fixture", 0);
        Assert.True(preview.IsSuccess, preview.Error);
        return Assert.IsType<CandidateBuildPreview>(preview.Value);
    }
}
