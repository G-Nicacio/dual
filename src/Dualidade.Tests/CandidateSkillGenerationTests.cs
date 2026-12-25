using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateSkillGenerationTests
{
    [Fact]
    public void BalancedBuysSpendExactlyTheBudgetUsingRealSkills()
    {
        var build = Value(Build(new()));
        Assert.Equal(18, build.Budget);
        Assert.Equal(SheetCatalog.Skills.Order(StringComparer.Ordinal), build.Skills.Select(s => s.Allocation.Id));
        Assert.All(build.Skills, skill => Assert.InRange(skill.Allocation.Points, 1, 2));
        Assert.Equal(18, build.Skills.Sum(s => s.Allocation.Points));
    }

    [Fact]
    public void LegalExtremeAllowsInstinctTenAndReflexesEightAndAllOtherSkillsZero()
    {
        var preferences = SheetCatalog.Skills.ToDictionary(id => id, id => id switch
        {
            "instinct" => new SkillPreference(Fixed: 10, Locked: true),
            "reflexes" => new SkillPreference(SecondaryWeight: 5),
            _ => new SkillPreference(Excluded: true)
        });
        var build = Value(Build(new(preferences, IncrementalSampling: true)));
        Assert.Equal(10, Skill(build, "instinct").Allocation.Points);
        Assert.Equal(8, Skill(build, "reflexes").Allocation.Points);
        Assert.All(build.Skills.Where(s => s.Allocation.Id is not ("instinct" or "reflexes")),
            skill => Assert.Equal(0, skill.Allocation.Points));
        preferences["instinct"] = new(Fixed: 11);
        Assert.False(Build(new(preferences)).IsSuccess);
    }

    [Fact]
    public void CognitivelyIneligibleSkillCannotBeBoughtAndCannotHideARequiredPurchase()
    {
        var evidence = new VerifiedCandidateSkills("npc", new HashSet<string>(StringComparer.Ordinal) { "medicine" });
        var build = Value(Build(new(IncrementalSampling: true), evidence));
        Assert.Equal(0, Skill(build, "medicine").Allocation.Points);
        Assert.True(Skill(build, "medicine").CognitivelyIneligible);
        var required = new Dictionary<string, SkillPreference> { ["medicine"] = new(Minimum: 1) };
        Assert.Equal("candidate_skill_requirement_ineligible:medicine", Build(new(required), evidence).Error);
    }

    [Fact]
    public void BoundExternalBonusIsIndependentOfThePurchaseBudget()
    {
        var evidence = new VerifiedCandidateSkills("npc", Bonuses: new Dictionary<string, VerifiedSkillBonus>
        {
            ["manipulation"] = new(5, "verified fixture")
        });
        var build = Value(Build(new(), evidence));
        Assert.Equal(18, build.Skills.Sum(s => s.Allocation.Points));
        Assert.Equal(5, Skill(build, "manipulation").Allocation.ExternalBonus);
        Assert.Equal("verified fixture", Skill(build, "manipulation").BonusSource);
        Assert.Equal("invalid_candidate_skill_evidence", Build(new(), evidence with { CandidateId = "other" }).Error);
    }

    [Fact]
    public void GroupsGuidePurchasesWithoutCreatingBonusesAndReplayInAnyInputOrder()
    {
        SkillGroupPreference[] groups = [new("movement", ["acrobatics", "athletics"], 5), new("social", ["persuasion"], 2)];
        var recipe = new CandidateSkillRecipe(Groups: groups, IncrementalSampling: true);
        var first = Value(Build(recipe));
        var second = Value(Build(recipe with { Groups = groups.Reverse().ToArray() }));
        Assert.Equal(first.Skills, second.Skills);
        Assert.All(first.Skills, skill => Assert.Equal(0, skill.Allocation.ExternalBonus));
        Assert.Equal(18, first.Skills.Sum(s => s.Allocation.Points));
    }

    [Fact]
    public void ImpossibleBoundsAndUnknownSkillIdsRejectTheRecipe()
    {
        var bounds = SheetCatalog.Skills.ToDictionary(id => id, _ => new SkillPreference(Maximum: 1));
        Assert.Equal("candidate_allocation_infeasible", Build(new(bounds)).Error);
        Assert.Equal("invalid_candidate_skill_recipe",
            Build(new(new Dictionary<string, SkillPreference> { ["invented"] = new() })).Error);
    }

    internal static Result<CandidateSkills> Build(CandidateSkillRecipe recipe, VerifiedCandidateSkills? evidence = null,
        CandidateAttributes? attributes = null) =>
        CandidateSkillGeneration.Build(attributes ?? CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1))),
            recipe, CandidateAttributeGenerationTests.Seed(), "recipe", 0, evidence);

    internal static CandidateSkills Value(Result<CandidateSkills> result)
    {
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateSkills>(result.Value);
    }

    private static GeneratedSkill Skill(CandidateSkills build, string id) => build.Skills.Single(s => s.Allocation.Id == id);
}
