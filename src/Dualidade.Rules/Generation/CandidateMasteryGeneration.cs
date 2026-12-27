using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record MasteryRankPreference(int Minimum = 0, int Maximum = 5, int? Fixed = null, decimal Weight = 1,
    bool Locked = false);
public sealed record WeightedTrainingRank(int Rank, double Weight);
public sealed record CandidateMasteryRecipe(IReadOnlyDictionary<string, MasteryRankPreference>? Groups = null,
    IReadOnlyDictionary<string, IReadOnlyList<WeightedTrainingRank>>? PriorTraining = null);

public sealed record VerifiedMasteryGroup(MasteryDefinition Definition, string Source, bool MechanicallyEligible,
    bool CognitivelyEligible);
public sealed record VerifiedMasteryHistory(MasteryProgress Progress, string Source);
public sealed record VerifiedMasteryTraining(string GroupId, int MaximumRank, string Source);
public sealed record VerifiedMasteryContext(string CandidateId, IReadOnlyList<VerifiedMasteryGroup> Groups,
    IReadOnlyList<VerifiedMasteryHistory>? History = null, IReadOnlyList<VerifiedMasteryTraining>? Training = null,
    // Capacidades raciais que este candidato aprendeu; a compra da maestria delas exige conhecê-las.
    IReadOnlyList<RacialAbility>? Racial = null);

public sealed record GeneratedMastery(MasteryProgress Progress, string DefinitionSource, string? HistoricalSource,
    string? TrainingSource, string? PurchaseSource);

public sealed class CandidateMasteries
{
    internal CandidateMasteries(CandidateSkills skills, MasteryDefinition[] definitions, GeneratedMastery[] masteries, int budget, VerifiedMasteryHistory[] historicalEvidence, RacialAbility[]? racial = null)
    {
        Skills = skills;
        Definitions = Array.AsReadOnly(definitions);
        Masteries = Array.AsReadOnly(masteries);
        Budget = budget;
        HistoricalEvidence = Array.AsReadOnly(historicalEvidence);
        RacialKnowledge = racial is { Length: > 0 } ? Array.AsReadOnly(racial) : null;
    }

    public CandidateSkills Skills { get; }
    public IReadOnlyList<MasteryDefinition> Definitions { get; }
    public IReadOnlyList<GeneratedMastery> Masteries { get; }
    public int Budget { get; }
    internal IReadOnlyList<VerifiedMasteryHistory> HistoricalEvidence { get; }

    public IReadOnlyList<RacialAbility>? RacialKnowledge { get; }

    // A ficha parcial deste candidato, só para leitura.
    public SheetState ProjectedSheet() => Project();
    internal SheetState Project() => Skills.Project() with { Masteries = Masteries.Select(m => m.Progress).ToArray(), RacialKnowledge = RacialKnowledge?.ToArray() };
}

public static class CandidateMasteryGeneration
{
    private static readonly int[] PurchasePolicy = [0, 1, 1, 1, 1, 1];

    public static Result<CandidateMasteries> Build(CandidateSkills skills, CandidateMasteryRecipe recipe,
        VerifiedMasteryContext authority, GenerationSeed seed, string recipeId, ulong slot)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(seed);
        if (authority.CandidateId != skills.Attributes.CandidateId || authority.Groups is null
            || authority.Groups.Any(group => group?.Definition is null || string.IsNullOrWhiteSpace(group.Definition.Id)
                || string.IsNullOrWhiteSpace(group.Source)))
            return Fail("invalid_mastery_generation_evidence");

        var groups = authority.Groups.OrderBy(group => group.Definition.Id, StringComparer.Ordinal).ToArray();
        var ids = groups.Select(group => group.Definition.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Count != groups.Length || recipe.Groups?.Keys.Any(id => !ids.Contains(id)) == true
            || recipe.PriorTraining?.Keys.Any(id => !ids.Contains(id)) == true)
            return Fail("unknown_or_duplicate_mastery_group");

        var histories = (authority.History ?? []).ToArray();
        var training = (authority.Training ?? []).ToArray();
        if (histories.Any(item => item?.Progress is not { } progress || !ids.Contains(progress.GroupId)
                || progress.Rank is < 0 or > 5 || progress.PurchasedPoints < 0 || progress.Experience < 0
                || string.IsNullOrWhiteSpace(item.Source))
            || histories.Select(item => item.Progress.GroupId).Distinct(StringComparer.Ordinal).Count() != histories.Length
            || training.Any(item => item is null || !ids.Contains(item.GroupId) || item.MaximumRank is < 0 or > 5
                || string.IsNullOrWhiteSpace(item.Source))
            || training.Select(item => item.GroupId).Distinct(StringComparer.Ordinal).Count() != training.Length)
            return Fail("invalid_mastery_generation_evidence");

        try
        {
            return Allocate(skills, recipe, groups, histories, training, authority.Racial is { Count: > 0 } known ? [.. known.Order()] : null, seed, recipeId, slot);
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

    private static Result<CandidateMasteries> Allocate(CandidateSkills skills, CandidateMasteryRecipe recipe,
        VerifiedMasteryGroup[] groups, VerifiedMasteryHistory[] histories, VerifiedMasteryTraining[] training, RacialAbility[]? racial,
        GenerationSeed seed, string recipeId, ulong slot)
    {
        var definitions = groups.Select(group => group.Definition).ToArray();
        var historyByGroup = histories.ToDictionary(item => item.Progress.GroupId, StringComparer.Ordinal);
        var trainingByGroup = training.ToDictionary(item => item.GroupId, StringComparer.Ordinal);
        var sheet = skills.Project() with { Masteries = histories.Select(item => item.Progress).ToArray(), RacialKnowledge = racial };
        if (!RacialKnowledgeRules.Valid(sheet))
            return Fail("invalid_racial_knowledge");
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet)).Masteries;
        var historicalSpent = SheetRules.Spent(sheet).Masteries;
        if (historicalSpent > budget)
            return Fail("candidate_mastery_history_exceeds_budget");

        var increments = new AllocationPreference[groups.Length];
        var startingRanks = new int[groups.Length];
        var trainedSources = new string?[groups.Length];
        for (var i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            var id = group.Definition.Id;
            var rank = historyByGroup.GetValueOrDefault(id)?.Progress.Rank ?? 0;
            var eligible = group.MechanicallyEligible && group.CognitivelyEligible;
            var choice = recipe.PriorTraining?.GetValueOrDefault(id);
            if (choice is not null)
            {
                var approval = trainingByGroup.GetValueOrDefault(id);
                if (!eligible || approval is null || choice.Any(option => option.Rank < rank || option.Rank > approval.MaximumRank))
                    return Fail($"candidate_mastery_training_unverified:{id}");
                var options = choice.Select(option => new WeightedCategory(option.Rank.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    option.Weight));
                var selected = new CategoricalDistribution(options).Sample(seed.CreateStream(recipeId, slot, $"mastery-training/{id}"));
                var target = int.Parse(selected, System.Globalization.CultureInfo.InvariantCulture);
                if (target > rank)
                {
                    var grant = SheetRules.Change(sheet, new(SheetAction.GrantMastery, MasteryId: id, Rank: target, Reason: approval.Source),
                        true, [], PurchasePolicy, definitions);
                    if (!grant.IsSuccess)
                        return Fail(grant.Error!);
                    sheet = grant.Value!;
                    rank = target;
                    trainedSources[i] = approval.Source;
                }
            }

            var preference = recipe.Groups?.GetValueOrDefault(id) ?? new();
            if (preference.Minimum < 0 || preference.Maximum > 5 || preference.Minimum > preference.Maximum
                || preference.Fixed < preference.Minimum || preference.Fixed > preference.Maximum || preference.Weight < 0
                || preference.Locked && preference.Fixed is null)
                return Fail($"invalid_candidate_mastery_preference:{id}");
            var minimum = Math.Max(rank, preference.Fixed ?? preference.Minimum);
            var maximum = Math.Min(eligible ? 5 : rank, preference.Fixed ?? preference.Maximum);
            if (minimum > maximum)
                return Fail($"candidate_mastery_rank_infeasible:{id}");
            startingRanks[i] = rank;
            increments[i] = new(minimum - rank, maximum - rank, preference.Weight);
        }

        // With the approved unit policy a planned increment is one purchase step. The engine executes each full rank package.
        var planned = CandidatePointAllocation.Allocate(budget - historicalSpent, increments);
        if (!planned.IsSuccess)
            return Fail(planned.Error!);
        for (var i = 0; i < groups.Length; i++)
        {
            var steps = planned.Value![i];
            if (steps == 0)
                continue;
            var purchase = SheetRules.Change(sheet,
                new(SheetAction.BuyMastery, MasteryId: definitions[i].Id, Rank: startingRanks[i] + steps),
                true, [], PurchasePolicy, definitions);
            if (!purchase.IsSuccess)
                return Fail(purchase.Error!);
            sheet = purchase.Value!;
        }

        if (SheetRules.Spent(sheet).Masteries != budget)
            return Fail("candidate_mastery_budget_not_satisfied");

        var generated = groups.Select((group, index) =>
        {
            var id = group.Definition.Id;
            var progress = sheet.Masteries.FirstOrDefault(mastery => mastery.GroupId == id);
            return progress is null ? null : new GeneratedMastery(progress, group.Source, historyByGroup.GetValueOrDefault(id)?.Source,
                trainedSources[index], planned.Value![index] == 0 ? null : "motor/unit-rank-purchase");
        }).OfType<GeneratedMastery>().ToArray();
        return Result<CandidateMasteries>.Success(new(skills, definitions, generated, budget, histories, racial));
    }

    private static Result<CandidateMasteries> Fail(string error) => Result<CandidateMasteries>.Fail(error);
}
