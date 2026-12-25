using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateMasteryGenerationTests
{
    [Fact]
    public void BuysRankPackagesAtUnitCostAndResetsXpOnlyOnPurchase()
    {
        var authority = Authority(history: [new(new("a", 1, 42), "historical evidence"), new(new("b", 2, 99), "historic b")]);
        var recipe = new CandidateMasteryRecipe(new Dictionary<string, MasteryRankPreference>
        {
            ["a"] = new(Fixed: 3, Locked: true),
            ["b"] = new(Fixed: 2, Locked: true)
        });
        var result = Value(Build(recipe, authority));
        Assert.Equal(2, result.Budget);
        var a = Pick(result, "a");
        var b = Pick(result, "b");
        Assert.Equal(new MasteryProgress("a", 3, 0, 2), a.Progress);
        Assert.Equal("historical evidence", a.HistoricalSource);
        Assert.Equal(new MasteryProgress("b", 2, 99), b.Progress);
        Assert.Equal(42, authority.History![0].Progress.Experience);
    }

    [Fact]
    public void CanBuyASingleRankAndEarmarkRemainingPointsForAnotherGroup()
    {
        var result = Value(Build(new(new Dictionary<string, MasteryRankPreference>
        {
            ["a"] = new(Fixed: 1),
            ["b"] = new(Fixed: 1)
        }), Authority()));
        Assert.Equal(1, Pick(result, "a").Progress.PurchasedPoints);
        Assert.Equal(1, Pick(result, "b").Progress.PurchasedPoints);
        Assert.Equal(2, result.Masteries.Sum(mastery => mastery.Progress.PurchasedPoints));
    }

    [Fact]
    public void ApprovedTrainingIsIndependentOfPurchasesAndHasCanonicalReplay()
    {
        var authority = Authority(training: [new("a", 3, "approved training")]);
        var training = new Dictionary<string, IReadOnlyList<WeightedTrainingRank>> { ["a"] = [new(3, 1), new(2, 0)] };
        var recipe = new CandidateMasteryRecipe(new Dictionary<string, MasteryRankPreference>
        {
            ["a"] = new(Fixed: 5),
            ["b"] = new(Fixed: 0, Locked: true)
        }, training);
        var first = Value(Build(recipe, authority));
        var second = Value(Build(recipe, authority with { Groups = authority.Groups.Reverse().ToArray() }));
        Assert.Equal(first.Masteries, second.Masteries);
        Assert.Equal(new MasteryProgress("a", 5, 0, 2), Pick(first, "a").Progress);
        Assert.Equal("approved training", Pick(first, "a").TrainingSource);
        Assert.Equal("candidate_mastery_training_unverified:a", Build(recipe, authority with { Training = null }).Error);
    }

    [Fact]
    public void IneligibleAndImpossibleConstraintsFailAndDoNotProduceRanks()
    {
        var authority = Authority();
        Assert.Equal("candidate_mastery_rank_infeasible:a", Build(new(new Dictionary<string, MasteryRankPreference>
        {
            ["a"] = new(Fixed: 1)
        }), authority with { Groups = [authority.Groups[0] with { CognitivelyEligible = false }, authority.Groups[1]] }).Error);
        var impossible = Build(new(new Dictionary<string, MasteryRankPreference>
        {
            ["a"] = new(Maximum: 1),
            ["b"] = new(Maximum: 0)
        }), authority);
        Assert.Equal("candidate_allocation_infeasible", impossible.Error);
        Assert.Null(impossible.Value);
        Assert.Equal("unknown_or_duplicate_mastery_group", Build(new(),
            authority with { Groups = [authority.Groups[0], authority.Groups[0]] }).Error);
    }

    [Fact]
    public void NewGenerationRejectsLegacyPurchasedPointsAboveTheNewNPlusOneBudget()
    {
        var authority = Authority(history: [new(new("a", 2, 123, 3), "legacy history")]);
        Assert.Equal("candidate_mastery_history_exceeds_budget", Build(new(), authority).Error);
        var ordinary = Value(Build(new(), Authority()));
        Assert.Equal(2, ordinary.Budget);
        Assert.Equal(2, ordinary.Masteries.Sum(mastery => mastery.Progress.PurchasedPoints));
    }

    [Fact]
    public void ExistingMotorStillRequiresAnExplicitPolicyAndEnforcesItsRankCap()
    {
        var authority = Authority();
        var definitions = authority.Groups.Select(group => group.Definition).ToArray();
        var sheet = SheetRules.Create();
        Assert.Equal("mastery_cost_policy_pending", SheetRules.Change(sheet,
            new(SheetAction.BuyMastery, MasteryId: "a", Rank: 1), true, [], null, definitions).Error);
        Assert.Equal("invalid_mastery", SheetRules.Change(sheet,
            new(SheetAction.BuyMastery, MasteryId: "a", Rank: 6), true, [], [0, 1, 1, 1, 1, 1], definitions).Error);
        Assert.Empty(sheet.Masteries);
    }

    internal static VerifiedMasteryContext Authority(IReadOnlyList<VerifiedMasteryHistory>? history = null,
        IReadOnlyList<VerifiedMasteryTraining>? training = null) => new("npc",
        [new(new("a", "Synthetic shared group A", true), "fixture", true, true),
         new(new("b", "Synthetic group B", false), "fixture", true, true)], history, training);

    internal static Result<CandidateMasteries> Build(CandidateMasteryRecipe recipe, VerifiedMasteryContext? authority = null,
        CandidateSkills? skills = null) => CandidateMasteryGeneration.Build(
            skills ?? CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new())),
            recipe, authority ?? Authority(), CandidateAttributeGenerationTests.Seed(), "recipe", 0);

    internal static CandidateMasteries Value(Result<CandidateMasteries> result)
    {
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateMasteries>(result.Value);
    }

    private static GeneratedMastery Pick(CandidateMasteries result, string id) =>
        Assert.Single(result.Masteries, mastery => mastery.Progress.GroupId == id);
}
