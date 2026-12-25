using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record SkillPreference(decimal Weight = 1, int Minimum = 0, int Maximum = 10, int? Fixed = null,
    bool Locked = false, bool Excluded = false, decimal SecondaryWeight = 0);

public sealed record SkillGroupPreference(string Id, IReadOnlyList<string> Skills, decimal Multiplier);
public sealed record CandidateSkillRecipe(IReadOnlyDictionary<string, SkillPreference>? Skills = null,
    IReadOnlyList<SkillGroupPreference>? Groups = null, bool IncrementalSampling = false);

public sealed record VerifiedSkillBonus(int Amount, string Source);
public sealed record VerifiedCandidateSkills(string CandidateId, IReadOnlySet<string>? CognitivelyIneligible = null,
    IReadOnlyDictionary<string, VerifiedSkillBonus>? Bonuses = null);

public sealed record GeneratedSkill(SkillAllocation Allocation, string PurchaseSource, string? BonusSource,
    bool CognitivelyIneligible);

public sealed class CandidateSkills
{
    internal CandidateSkills(CandidateAttributes attributes, int budget, GeneratedSkill[] skills)
    {
        Attributes = attributes;
        Budget = budget;
        Skills = Array.AsReadOnly(skills);
    }

    public CandidateAttributes Attributes { get; }
    public int Budget { get; }
    public IReadOnlyList<GeneratedSkill> Skills { get; }

    internal SheetState Project() => Attributes.Project(Skills.Select(skill => skill.Allocation).ToArray());
}

public static class CandidateSkillGeneration
{
    public static Result<CandidateSkills> Build(CandidateAttributes attributes, CandidateSkillRecipe recipe,
        GenerationSeed seed, string recipeId, ulong slot, VerifiedCandidateSkills? evidence = null)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(seed);

        var ids = SheetCatalog.Skills.Order(StringComparer.Ordinal).ToArray();
        var known = ids.ToHashSet(StringComparer.Ordinal);
        var groups = (recipe.Groups ?? []).OrderBy(group => group.Id, StringComparer.Ordinal).ToArray();
        if (recipe.Skills?.Keys.Any(id => !known.Contains(id)) == true
            || groups.Any(group => string.IsNullOrWhiteSpace(group.Id) || group.Multiplier < 0
                || group.Skills is null || group.Skills.Count == 0 || group.Skills.Any(id => !known.Contains(id))
                || group.Skills.Distinct(StringComparer.Ordinal).Count() != group.Skills.Count)
            || groups.Select(group => group.Id).Distinct(StringComparer.Ordinal).Count() != groups.Length)
            return Fail("invalid_candidate_skill_recipe");

        if (evidence is not null && (evidence.CandidateId != attributes.CandidateId
            || evidence.CognitivelyIneligible?.Any(id => !known.Contains(id)) == true
            || evidence.Bonuses?.Any(pair => !known.Contains(pair.Key) || pair.Value is null
                || string.IsNullOrWhiteSpace(pair.Value.Source)) == true))
            return Fail("invalid_candidate_skill_evidence");

        try
        {
            var budget = SheetRules.Budget(attributes.Identity.Level, attributes.Potential.Value!.Value).Skills;
            var bounds = new AllocationPreference[ids.Length];
            var ineligible = new bool[ids.Length];
            for (var index = 0; index < ids.Length; index++)
            {
                var id = ids[index];
                var preference = recipe.Skills?.GetValueOrDefault(id) ?? new();
                if (preference.Minimum < 0 || preference.Maximum is < 0 or > 10 || preference.Minimum > preference.Maximum
                    || preference.Weight < 0 || preference.SecondaryWeight < 0 || preference.Locked && preference.Fixed is null
                    || preference.Fixed < preference.Minimum || preference.Fixed > preference.Maximum)
                    return Fail($"invalid_candidate_skill_preference:{id}");

                ineligible[index] = evidence?.CognitivelyIneligible?.Contains(id) == true;
                var unavailable = ineligible[index] || preference.Excluded;
                if (unavailable && (preference.Minimum > 0 || preference.Fixed > 0))
                    return Fail($"candidate_skill_requirement_ineligible:{id}");

                var weight = preference.Weight + preference.SecondaryWeight;
                foreach (var group in groups.Where(group => group.Skills.Contains(id, StringComparer.Ordinal)))
                    weight *= group.Multiplier;

                bounds[index] = unavailable ? new(0, 0, weight)
                    : new(preference.Fixed ?? preference.Minimum, preference.Fixed ?? preference.Maximum, weight);
            }

            var bought = recipe.IncrementalSampling
                ? AllocateIncrementally(budget, ids, bounds, seed.CreateStream(recipeId, slot, "skill-purchases"))
                : CandidatePointAllocation.Allocate(budget, bounds);
            if (!bought.IsSuccess)
                return Fail(bought.Error!);

            var skills = ids.Select((id, index) =>
            {
                var bonus = evidence?.Bonuses?.GetValueOrDefault(id);
                var points = bought.Value![index];
                _ = checked(points + (bonus?.Amount ?? 0));
                var source = recipe.Skills?.GetValueOrDefault(id)?.Fixed.HasValue == true ? "recipe/fixed"
                    : recipe.IncrementalSampling ? "recipe/incremental" : "recipe/proportional";
                return new GeneratedSkill(new(id, points, bonus?.Amount ?? 0), source, bonus?.Source, ineligible[index]);
            }).ToArray();

            var candidate = new CandidateSkills(attributes, budget, skills);
            return SheetRules.Spent(candidate.Project()).Skills == budget
                ? Result<CandidateSkills>.Success(candidate)
                : Fail("candidate_skill_budget_not_satisfied");
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
        catch (ArgumentException error)
        {
            return Fail(error.Message);
        }
        catch (InvalidOperationException error)
        {
            return Fail(error.Message);
        }
    }

    private static Result<int[]> AllocateIncrementally(int budget, string[] ids, AllocationPreference[] bounds,
        GenerationRandom random)
    {
        if (!CandidatePointAllocation.Feasible(budget, bounds))
            return Result<int[]>.Fail("candidate_allocation_infeasible");
        var amounts = bounds.Select(bound => bound.Minimum).ToArray();
        var indices = ids.Select((id, index) => (id, index)).ToDictionary(entry => entry.id, entry => entry.index, StringComparer.Ordinal);
        for (var spent = amounts.Sum(); spent < budget; spent++)
        {
            var active = Enumerable.Range(0, ids.Length).Where(i => amounts[i] < bounds[i].Maximum).ToArray();
            var even = active.All(index => bounds[index].Weight == 0);
            var weights = active.Select(i => new WeightedCategory(ids[i], even ? 1 : (double)bounds[i].Weight));
            var selected = new CategoricalDistribution(weights).Sample(random);
            amounts[indices[selected]]++;
        }
        return Result<int[]>.Success(amounts);
    }

    private static Result<CandidateSkills> Fail(string error) => Result<CandidateSkills>.Fail(error);
}
