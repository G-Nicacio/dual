using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateTalentGenerationTests
{
    [Fact]
    public void SharedTransitivePrerequisiteIsPurchasedOnceAndExactBudgetIsFilled()
    {
        var result = Solve(Campaign(Node("root", 1), Node("a", 1, "root"), Node("b", 1, "a", "root"), Node("c", 1, "root")),
            Recipe(("b", CandidateTalentPreference.Required), ("c", CandidateTalentPreference.Required)));
        var build = Value(result);
        Assert.Equal(new[] { "root", "a", "b", "c" }, build.Talents.Select(talent => talent.Acquisition.DefinitionId));
        Assert.Equal(4, build.Budget);
        Assert.Equal(4, build.Talents.Sum(talent => talent.Acquisition.Cost));
    }

    [Fact]
    public void BacktrackingEscapesPreferredDeadEndAndSearchLimitStaysInconclusive()
    {
        var campaign = Campaign(Node("a", 3), Node("b", 2), Node("c", 2));
        var recipe = Recipe(("a", CandidateTalentPreference.Favored));
        var solved = Solve(campaign, recipe);
        Assert.Equal(new[] { "b", "c" }, Value(solved).Talents.Select(talent => talent.Acquisition.DefinitionId));
        Assert.True(solved.Attempts > 3);
        var limited = Solve(campaign, recipe with { SearchLimit = 1 });
        Assert.Equal(FiniteSearchStatus.ComputationalLimit, limited.Status);
        Assert.Contains("candidate_talent_search_limit", limited.Diagnostics);
        Assert.Null(limited.Build);
    }

    [Fact]
    public void ProvesInsufficiencyAndRejectsRequiredExcludedDependency()
    {
        var missing = Solve(Campaign(Node("only", 3)));
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, missing.Status);
        Assert.Contains("candidate_talent_catalog_insufficient", missing.Diagnostics);
        var excluded = Solve(Campaign(Node("base", 1), Node("combo", 3, "base")),
            Recipe(("combo", CandidateTalentPreference.Required), ("base", CandidateTalentPreference.Excluded)));
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, excluded.Status);
        Assert.Contains("candidate_required_talent_unavailable:combo", excluded.Diagnostics);
    }

    [Fact]
    public void HistoricalRevisionIsPreservedAndCanSatisfyNewPrerequisitesWithoutRepurchase()
    {
        var old = Node("root", 1) with { MaxUses = 2, RestRecharge = RechargeKind.Long };
        var current = old with { Version = "v2", Cost = 2 };
        var campaign = Campaign(current, Node("child", 3, "root")) with { TalentRevisionHistory = [old] };
        var context = Context(campaign) with
        {
            History = [new(new("root", "v1", 1, MaxUses: 2, RemainingUses: 1, RestRecharge: RechargeKind.Long), "history")]
        };
        var result = CandidateTalentGeneration.Build(Masteries(),
            new(new Dictionary<string, TalentPreference> { ["root"] = new(CandidateTalentPreference.Required, "v1") }), context);
        var build = Value(result);
        var retained = Assert.Single(build.Talents, talent => talent.Historical);
        Assert.Equal("v1", retained.Acquisition.Version);
        Assert.Equal(1, retained.Acquisition.Cost);
        Assert.Equal(1, retained.Acquisition.RemainingUses);
        Assert.Equal(4, build.Talents.Sum(talent => talent.Acquisition.Cost));
    }

    [Theory]
    [InlineData(2, 240)]
    [InlineData(.75, 90)]
    public void ApprovedPotentialModificationRepairsTheExactBudgetWithNoGeneticReroll(double multiplier, int expectedBudget)
    {
        var potential = PotentialNode("potential", (decimal)multiplier);
        var campaign = Authorize(Campaign(potential), potential);
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1, FixedEnergyStock: 987,
            Attributes: new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Will] = new(Fixed: 12, Locked: true) })));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attributes));
        var masteries = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: skills));
        var context = Context(campaign) with { RepairedEligibilityContext = _ => "candidate-context" };
        var build = Value(CandidateTalentGeneration.Build(masteries, new(), context));
        Assert.Equal(120, attributes.Budget);
        Assert.Equal(1m, build.Attributes.Potential.Value);
        Assert.Equal((decimal)multiplier, build.Attributes.EffectivePotential);
        Assert.Equal(expectedBudget, build.Attributes.Budget);
        Assert.Equal(expectedBudget, build.Attributes.Attributes.Sum(item => item.Allocation.NaturalBudgetCost + item.Allocation.InvestedPoints));
        Assert.Equal(attributes.EnergyStock, build.Attributes.EnergyStock);
        Assert.Equal(12m, build.Attributes.Attributes.Single(item => item.Allocation.Kind == AttributeKind.Will).Derived.Base);
        Assert.Equal(987m, build.Energy!.Stock);
    }

    [Fact]
    public void RepairNeedsFreshContextEvidenceAndNeverUsesLegacyAuthorizationFallback()
    {
        var potential = PotentialNode("potential", 2);
        var legacy = Campaign(potential);
        var unavailable = Solve(legacy, Recipe(("potential", CandidateTalentPreference.Required)));
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, unavailable.Status);

        var authorized = Authorize(legacy, potential);
        var missing = Solve(authorized);
        Assert.Contains("candidate_talent_repair_context_unverified", missing.Diagnostics);
        var stale = CandidateTalentGeneration.Build(Masteries(), new(),
            Context(authorized) with { RepairedEligibilityContext = _ => "stale" });
        Assert.Contains("candidate_talent_revalidation:potential:talent_gate:EligibilityAndKnowledge:Unknown", stale.Diagnostics);
    }

    [Fact]
    public void MultipleSourcesAndNonUnitBasePotentialFollowTheExistingEnginePolicy()
    {
        var first = PotentialNode("first", 2) with { Cost = 2 };
        var second = PotentialNode("second", 3) with { Cost = 2 };
        var campaign = Authorize(Campaign(first, second), first, second);
        var conflict = CandidateTalentGeneration.Build(Masteries(), new(),
            Context(campaign) with { RepairedEligibilityContext = _ => "candidate-context" });
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, conflict.Status);
        Assert.Contains(conflict.Diagnostics, error => error.Contains("potential_policy_pending", StringComparison.Ordinal));

        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1.5m)));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attributes));
        var masteries = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: skills));
        var node = PotentialNode("conflict", 2);
        var result = CandidateTalentGeneration.Build(masteries, new(),
            Context(Authorize(Campaign(node), node)) with { RepairedEligibilityContext = _ => "candidate-context" });
        Assert.Contains(result.Diagnostics, error => error.Contains("potential_policy_pending", StringComparison.Ordinal));
    }

    [Fact]
    public void RepairBacktracksWhenALockedAttributeMakesThePreferredPackageImpossible()
    {
        var limited = PotentialNode("small", .6m);
        var campaign = Authorize(Campaign(limited, Node("safe", 4)), limited);
        var attrs = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1,
            Attributes: new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Will] = new(Fixed: 40, Locked: true) })));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attrs));
        var masteries = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: skills));
        var result = CandidateTalentGeneration.Build(masteries, Recipe(("small", CandidateTalentPreference.Favored)),
            Context(campaign) with { RepairedEligibilityContext = _ => "candidate-context" });
        Assert.Equal("safe", Assert.Single(Value(result).Talents).Acquisition.DefinitionId);
        Assert.True(result.Attempts >= 4);
    }

    private static CandidateTalentRecipe Recipe(params (string Id, CandidateTalentPreference Preference)[] choices) =>
        new(choices.ToDictionary(choice => choice.Id, choice => new TalentPreference(choice.Preference)));

    private static TalentDefinition PotentialNode(string id, decimal value) => Node(id, 4) with
    {
        Effects = [new(TalentEffectKind.AttributeBudgetPotential, "synthetic effect", value)]
    };

    private static CampaignState Authorize(CampaignState campaign, params TalentDefinition[] nodes) => campaign with
    {
        TalentExecutorAuthorizations = nodes.Select(node => new TalentExecutorAuthorization(new(node.Id, node.Version),
            TalentExecutorRules.Fingerprint(node), new Guid("00000000-0000-0000-0000-000000000002"), "synthetic fixture")).ToArray()
    };

    private static CandidateTalentResult Solve(CampaignState campaign, CandidateTalentRecipe? recipe = null) =>
        CandidateTalentGeneration.Build(Masteries(), recipe ?? new(), Context(campaign));

    private static CandidateTalentBuild Value(CandidateTalentResult result)
    {
        Assert.True(result.Status == FiniteSearchStatus.ValidDomain, string.Join(", ", result.Diagnostics));
        return Assert.IsType<CandidateTalentBuild>(result.Build);
    }
}
