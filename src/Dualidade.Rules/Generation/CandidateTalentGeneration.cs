using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record GeneratedTalent(TalentAcquisition Acquisition, string Source, bool Historical);
public sealed record CandidateTalentBuild(CandidateAttributes Attributes, IReadOnlyList<GeneratedTalent> Talents,
    int Budget, decimal HpMaximum, EnergyDerived? Energy)
{
    internal CandidateMasteries? SourceMasteries { get; init; }
    internal Guid SourceCampaignId { get; init; }
    internal long SourceCampaignRevision { get; init; }
    internal bool ProspectiveEnergy { get; init; }
    internal string? EnergyAuthority { get; init; }
}
public sealed record CandidateTalentResult(FiniteSearchStatus Status, CandidateTalentBuild? Build,
    IReadOnlyList<string> Diagnostics, int Attempts);

public static class CandidateTalentGeneration
{
    public static CandidateTalentResult Build(CandidateMasteries masteries, CandidateTalentRecipe recipe,
        VerifiedTalentContext context)
    {
        var prepared = CandidateTalentEligibility.Prepare(masteries, recipe, context);
        if (!prepared.IsSuccess)
            return Failure(FiniteSearchStatus.InvalidConfiguration, prepared.Error!);
        var plan = prepared.Value!;
        if (plan.Diagnostics.Length != 0)
            return new(FiniteSearchStatus.InvalidConfiguration, null, Array.AsReadOnly(plan.Diagnostics), 0);

        try
        {
            return Solve(masteries, recipe, context, plan);
        }
        catch (OverflowException)
        {
            return Failure(FiniteSearchStatus.InvalidConfiguration, "numeric_overflow");
        }
    }

    private static CandidateTalentResult Solve(CandidateMasteries masteries, CandidateTalentRecipe recipe,
        VerifiedTalentContext context, CandidateTalentPlan plan)
    {
        var sheet = masteries.Project();
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet)).Talents;
        var history = plan.History.ToDictionary(item => item.Acquisition.DefinitionId, StringComparer.Ordinal);
        var costs = plan.Order.ToDictionary(node => node.Id, node => node.Cost, StringComparer.Ordinal);
        var selected = history.Keys.ToHashSet(StringComparer.Ordinal);
        var historicalSpent = plan.History.Sum(item => (long)item.Acquisition.Cost);
        if (historicalSpent > budget)
            return Failure(FiniteSearchStatus.ProvenInfeasible, "candidate_talent_history_exceeds_budget");

        foreach (var (id, preference) in (recipe.Preferences ?? new Dictionary<string, TalentPreference>())
            .OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            if (history.TryGetValue(id, out var existing))
            {
                if (preference.Priority == CandidateTalentPreference.Excluded
                    || preference.Version is { } version && version != existing.Acquisition.Version)
                    return Failure(FiniteSearchStatus.InvalidConfiguration, $"candidate_talent_history_conflicts_with_recipe:{id}");
                continue;
            }
            if (preference.Priority != CandidateTalentPreference.Required)
                continue;
            if (!plan.Availability.TryGetValue(id, out var required) || !required.Eligible)
            {
                var reasons = (required?.Diagnostics ?? []).Prepend($"candidate_required_talent_unavailable:{id}");
                return new(FiniteSearchStatus.ProvenInfeasible, null, Array.AsReadOnly(reasons.ToArray()), 0);
            }
            selected.UnionWith(required.PrerequisitePackage);
        }

        long Price(HashSet<string> ids) => historicalSpent + ids.Where(id => !history.ContainsKey(id)).Sum(id => (long)costs[id]);
        bool Compatible(HashSet<string> ids) => plan.Conflicts.All(pair => !ids.Contains(pair.First) || !ids.Contains(pair.Second));

        var price = Price(selected);
        if (price > budget || !Compatible(selected))
            return Failure(FiniteSearchStatus.ProvenInfeasible, "candidate_required_talent_packages_incompatible");

        var options = plan.Availability.Values.Where(item => item.Eligible && !selected.Contains(item.Pin.Id))
            .OrderBy(item => Priority(item.Preference)).ThenBy(item => item.Pin.Id, StringComparer.Ordinal).ToArray();
        var attempts = 0;
        var hitLimit = false;
        var failures = new SortedSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<(int Start, string Selection)>();
        var outcome = Search(selected, price, 0);
        if (outcome is not null)
            return new(FiniteSearchStatus.ValidDomain, outcome, [], attempts);
        if (hitLimit)
            return new(FiniteSearchStatus.ComputationalLimit, null,
                Array.AsReadOnly(failures.Prepend("candidate_talent_search_limit").ToArray()), attempts);

        var reason = failures.Count == 0 ? "candidate_talent_catalog_insufficient"
            : "candidate_talent_no_valid_exact_package";
        return new(FiniteSearchStatus.ProvenInfeasible, null, Array.AsReadOnly(failures.Prepend(reason).ToArray()), attempts);

        CandidateTalentBuild? Search(HashSet<string> ids, long spent, int start)
        {
            if (spent == budget)
            {
                if (attempts == recipe.SearchLimit)
                {
                    hitLimit = true;
                    return null;
                }
                attempts++;
                var build = Materialize(masteries, context, plan, history, ids, budget);
                if (build.IsSuccess)
                    return build.Value;
                failures.Add(build.Error!);
                return null;
            }

            // Length-prefix IDs: catalog IDs are not constrained to a delimiter-free alphabet.
            var signature = string.Concat(ids.Order(StringComparer.Ordinal)
                .Select(id => FormattableString.Invariant($"{id.Length}:{id}")));
            if (!visited.Add((start, signature)))
                return null;

            for (var i = start; i < options.Length && !hitLimit; i++)
            {
                var option = options[i];
                if (ids.Contains(option.Pin.Id))
                    continue;
                if (attempts == recipe.SearchLimit)
                {
                    hitLimit = true;
                    break;
                }
                attempts++;
                var next = new HashSet<string>(ids, StringComparer.Ordinal);
                next.UnionWith(option.PrerequisitePackage);
                var total = Price(next);
                if (total > budget || !Compatible(next))
                    continue;
                var result = Search(next, total, i + 1);
                if (result is not null)
                    return result;
            }

            return null;
        }
    }

    private static Result<CandidateTalentBuild> Materialize(CandidateMasteries masteries, VerifiedTalentContext context,
        CandidateTalentPlan plan, Dictionary<string, VerifiedTalentHistory> history, HashSet<string> ids, int budget)
    {
        try
        {
            var original = masteries.Skills.Attributes;
            var sheet = masteries.Project();
            // Keep the already authorized naturals. Temporarily move the uncommitted investments out of the
            // engine purchase projection so a lower effective budget can be repaired after acquisition.
            sheet = sheet with
            {
                Attributes = sheet.Attributes.Select(attribute => attribute with { InvestedPoints = 0 }).ToArray(),
                Talents = plan.History.Select(item => item.Acquisition).ToArray()
            };
            var additions = plan.Order.Where(node => ids.Contains(node.Id) && !history.ContainsKey(node.Id)).ToArray();
            foreach (var node in additions)
            {
                var purchase = SheetRules.Change(sheet, new(SheetAction.AcquireTalent, TalentId: node.Id), true,
                    plan.Order, null, masteries.Definitions.ToArray());
                if (!purchase.IsSuccess)
                    return Result<CandidateTalentBuild>.Fail($"candidate_talent_purchase:{node.Id}:{purchase.Error}");
                sheet = purchase.Value!;
            }

            var potential = SheetRules.Potential(sheet);
            var repaired = CandidateAttributeGeneration.Rebalance(original, potential);
            if (!repaired.IsSuccess)
                return Result<CandidateTalentBuild>.Fail($"candidate_talent_attribute_repair:{repaired.Error}");
            var attributes = repaired.Value!;
            sheet = sheet with { Attributes = attributes.Attributes.Select(item => item.Allocation).ToArray() };
            var validation = SheetRules.Validate(sheet, masteries.Definitions.ToArray());
            if (!validation.IsSuccess)
                return Result<CandidateTalentBuild>.Fail(validation.Error!);
            var spent = SheetRules.Spent(sheet);
            if (spent.Talents != budget || spent.Attributes != attributes.Budget)
                return Result<CandidateTalentBuild>.Fail("candidate_talent_budget_not_satisfied");

            var eligibility = potential == original.EffectivePotential
                ? context.EligibilityContext : context.RepairedEligibilityContext?.Invoke(sheet);
            if (additions.Length != 0 && string.IsNullOrWhiteSpace(eligibility))
                return Result<CandidateTalentBuild>.Fail("candidate_talent_repair_context_unverified");
            foreach (var node in additions)
            {
                var assessment = CandidateTalentEligibility.Assess(node, plan.Entries[node.Id], context, sheet, eligibility);
                if (assessment.Diagnostics.Length != 0)
                    return Result<CandidateTalentBuild>.Fail($"candidate_talent_revalidation:{node.Id}:{assessment.Diagnostics[0]}");
            }

            var authority = context.ProspectiveEnergy ? CandidateEnergyAuthority.Capture(context.Campaign, sheet) : null;
            if (authority is not null && !authority.IsSuccess)
                return Result<CandidateTalentBuild>.Fail(authority.Error!);
            EnergyDerived? energy = null;
            if (sheet.Secrets.EnergyStock is not null)
            {
                var derived = EnergyRules.Derive(context.ProspectiveEnergy ? context.Campaign : null, sheet);
                if (!derived.IsSuccess)
                    return Result<CandidateTalentBuild>.Fail(derived.Error!);
                energy = derived.Value!;
            }

            var sources = plan.Order.ToDictionary(node => node.Id, node => node.Source, StringComparer.Ordinal);
            var talents = sheet.Talents.Select(item => history.TryGetValue(item.DefinitionId, out var owned)
                ? new GeneratedTalent(item, owned.Source, true)
                : new GeneratedTalent(item, sources[item.DefinitionId], false)).ToArray();
            return Result<CandidateTalentBuild>.Success(new(attributes, Array.AsReadOnly(talents), budget, SheetRules.HpMaximum(sheet), energy)
            {
                SourceMasteries = masteries,
                SourceCampaignId = context.Campaign.Id,
                SourceCampaignRevision = context.Campaign.Revision,
                ProspectiveEnergy = context.ProspectiveEnergy,
                EnergyAuthority = authority?.Value
            });
        }
        catch (InvalidOperationException error)
        {
            return Result<CandidateTalentBuild>.Fail(error.Message);
        }
        catch (OverflowException)
        {
            return Result<CandidateTalentBuild>.Fail("numeric_overflow");
        }
    }

    private static int Priority(CandidateTalentPreference preference) => preference switch
    {
        CandidateTalentPreference.Favored => 0,
        CandidateTalentPreference.Disfavored => 2,
        _ => 1
    };

    private static CandidateTalentResult Failure(FiniteSearchStatus status, string error) =>
        new(status, null, Array.AsReadOnly(new[] { error }), 0);
}
