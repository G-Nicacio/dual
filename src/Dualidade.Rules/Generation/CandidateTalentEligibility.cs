using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum CandidateTalentPreference { Neutral, Required, Favored, Disfavored, Excluded }

public sealed record TalentPreference(CandidateTalentPreference Priority, string? Version = null);
public sealed record CandidateTalentRecipe(IReadOnlyDictionary<string, TalentPreference>? Preferences = null,
    int SearchLimit = 10_000);
public sealed record VerifiedTalentHistory(TalentAcquisition Acquisition, string Source);
public sealed record VerifiedTalentConflict(CatalogDefinitionKey First, CatalogDefinitionKey Second, string Source);

// Obtained from an authoritative server snapshot and evidence resolver, never a recipe or client DTO.
public sealed record VerifiedTalentContext(CampaignState Campaign, string CandidateId, string EligibilityContext,
    IReadOnlyList<CatalogGateEvidence> Evidence, IReadOnlyList<VerifiedTalentHistory>? History = null,
    IReadOnlyList<VerifiedTalentConflict>? Conflicts = null, Func<SheetState, string>? RepairedEligibilityContext = null)
{
    internal string? ResolvedSheetFingerprint { get; init; }
    internal bool ProspectiveEnergy { get; init; }

    public static string Scope(CampaignState campaign, string candidateId, string eligibilityContext) =>
        FormattableString.Invariant($"{campaign.Id:N}/{campaign.Revision}/{candidateId.Length}:{candidateId}/{eligibilityContext}");
}

public sealed record CandidateTalentAvailability(DefinitionPin Pin, CandidateTalentPreference Preference,
    IReadOnlyDictionary<CatalogGate, CatalogGateState> Gates, IReadOnlyList<string> PrerequisitePackage,
    IReadOnlyList<string> Diagnostics)
{
    public bool Eligible => Diagnostics.Count == 0;
}

public sealed record CandidateTalentEligibilityReport(IReadOnlyList<CandidateTalentAvailability> Talents,
    IReadOnlyList<string> Diagnostics);

internal sealed record CandidateTalentPlan(TalentDefinition[] Order,
    Dictionary<string, CandidateTalentAvailability> Availability, Dictionary<string, CatalogInventoryEntry> Entries,
    VerifiedTalentHistory[] History, (string First, string Second)[] Conflicts, string[] Diagnostics);

public static class CandidateTalentEligibility
{
    public static Result<CandidateTalentEligibilityReport> Inspect(CandidateMasteries masteries, CandidateTalentRecipe recipe,
        VerifiedTalentContext context)
    {
        var plan = Prepare(masteries, recipe, context);
        if (!plan.IsSuccess)
            return Result<CandidateTalentEligibilityReport>.Fail(plan.Error!);
        var value = plan.Value!;
        return Result<CandidateTalentEligibilityReport>.Success(new(
            Array.AsReadOnly(value.Availability.Values.OrderBy(item => item.Pin.Id, StringComparer.Ordinal).ToArray()),
            Array.AsReadOnly(value.Diagnostics)));
    }

    internal static Result<CandidateTalentPlan> Prepare(CandidateMasteries masteries, CandidateTalentRecipe recipe,
        VerifiedTalentContext context)
    {
        ArgumentNullException.ThrowIfNull(masteries);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(context);
        if (context.Campaign is null || context.Campaign.Id == Guid.Empty
            || context.CandidateId != masteries.Skills.Attributes.CandidateId || string.IsNullOrWhiteSpace(context.EligibilityContext)
            || context.Evidence is null || context.Evidence.Any(item => item is null))
            return Result<CandidateTalentPlan>.Fail("invalid_candidate_talent_context");

        if (context.ResolvedSheetFingerprint is { } fingerprint
            && (context.EligibilityContext != fingerprint || CandidateTalentAuthority.SheetFingerprint(masteries) != fingerprint))
            return Result<CandidateTalentPlan>.Fail("candidate_talent_context_sheet_changed");

        if (context.ProspectiveEnergy && (context.ResolvedSheetFingerprint is null || context.History?.Count > 0 || context.Conflicts?.Count > 0))
            return Result<CandidateTalentPlan>.Fail("energy_prospective_context_unavailable");

        var current = context.Campaign.TalentCatalog ?? [];
        if (current.Length > 1000 || current.Any(node => node is null || string.IsNullOrWhiteSpace(node.Id)
            || string.IsNullOrWhiteSpace(node.Version) || node.Prerequisites is null
            || node.Prerequisites.Any(string.IsNullOrWhiteSpace))
            || current.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != current.Length)
            return BrokenCatalog("invalid_current_talent_revisions");

        var graph = OrderCatalog(current);
        if (graph.Errors.Length != 0)
            return BrokenCatalog(graph.Errors);
        var inventory = CatalogGateRules.Inspect(context.Campaign, context.ProspectiveEnergy);
        if (!inventory.IsSuccess)
            return BrokenCatalog(inventory.Error!);
        var stock = inventory.Value!.Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Talent)
            .ToDictionary(item => (item.Entry.Key.Id, item.Entry.Key.Version), item => item.Entry);
        var currentEntries = current.ToDictionary(node => node.Id, node => stock[(node.Id, node.Version)], StringComparer.Ordinal);

        if (recipe.SearchLimit < 1 || recipe.Preferences?.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null
            || !Enum.IsDefined(pair.Value.Priority)) == true)
            return Result<CandidateTalentPlan>.Fail("invalid_candidate_talent_preferences");

        var history = (context.History ?? []).OrderBy(item => item?.Acquisition?.DefinitionId, StringComparer.Ordinal).ToArray();
        var revisions = SheetCatalog.Revisions(context.Campaign).ToDictionary(node => (node.Id, node.Version));
        if (history.Any(item => item?.Acquisition is not { } owned || string.IsNullOrWhiteSpace(item.Source)
            || !revisions.TryGetValue((owned.DefinitionId, owned.Version), out var definition)
            || !MatchesHistory(owned, definition))
            || history.Select(item => item.Acquisition.DefinitionId).Distinct(StringComparer.Ordinal).Count() != history.Length)
            return Result<CandidateTalentPlan>.Fail("candidate_talent_history_unverified");

        if (!context.ProspectiveEnergy && history.Any(item => item.Acquisition.Version == ReviewedEnergyFlow.Version))
            return Result<CandidateTalentPlan>.Fail("candidate_energy_generation_not_promoted");

        var historicalKeys = history.ToDictionary(item => item.Acquisition.DefinitionId,
            item => stock[(item.Acquisition.DefinitionId, item.Acquisition.Version)].Key, StringComparer.Ordinal);
        if (recipe.Preferences?.Keys.Any(id => !currentEntries.ContainsKey(id) && !historicalKeys.ContainsKey(id)) == true)
            return Result<CandidateTalentPlan>.Fail("invalid_candidate_talent_preferences");
        var conflicts = context.Conflicts ?? [];
        if (conflicts.Any(conflict => conflict is null || string.IsNullOrWhiteSpace(conflict.Source)
            || conflict.First.Id == conflict.Second.Id || !KnownKey(conflict.First) || !KnownKey(conflict.Second)))
            return Result<CandidateTalentPlan>.Fail("candidate_talent_conflict_unverified");
        var pairs = conflicts.Where(conflict => ActiveKey(conflict.First) && ActiveKey(conflict.Second))
            .Select(conflict => NormalizePair(conflict.First.Id, conflict.Second.Id)).Distinct()
            .OrderBy(pair => pair.Item1, StringComparer.Ordinal).ThenBy(pair => pair.Item2, StringComparer.Ordinal).ToArray();

        var sheet = masteries.Project();
        var available = new Dictionary<string, CandidateTalentAvailability>(StringComparer.Ordinal);
        var packages = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var node in graph.Order)
        {
            var preference = recipe.Preferences?.GetValueOrDefault(node.Id);
            var package = new HashSet<string>(StringComparer.Ordinal);
            var errors = new List<string>();
            foreach (var prerequisite in node.Prerequisites.Order(StringComparer.Ordinal))
            {
                if (historicalKeys.ContainsKey(prerequisite))
                    continue;
                package.UnionWith(packages[prerequisite]);
                if (!available[prerequisite].Eligible)
                    errors.Add($"talent_prerequisite_unavailable:{prerequisite}");
            }

            package.Add(node.Id);
            packages.Add(node.Id, package);
            if (node.MinimumLevel > sheet.Level)
                errors.Add("talent_level_unmet");
            if (preference?.Version is { } version && version != node.Version)
                errors.Add("talent_revision_not_current");
            if (preference?.Priority == CandidateTalentPreference.Excluded)
                errors.Add("talent_excluded");
            if (historicalKeys.ContainsKey(node.Id))
                errors.Add("talent_already_acquired");

            var gate = Assess(node, currentEntries[node.Id], context, sheet, context.EligibilityContext);
            errors.AddRange(gate.Diagnostics);

            // Treat true conflicts as requirements; antisynergy remains a preference.
            foreach (var (first, second) in pairs)
            {
                if ((package.Contains(first) || historicalKeys.ContainsKey(first))
                    && (package.Contains(second) || historicalKeys.ContainsKey(second)))
                    errors.Add($"talent_incompatible:{first}/{second}");
            }

            available.Add(node.Id, new(new(node.Id, node.Version), preference?.Priority ?? CandidateTalentPreference.Neutral,
                gate.Gates, Array.AsReadOnly(package.Order(StringComparer.Ordinal).ToArray()), Array.AsReadOnly(errors.ToArray())));
        }

        return Result<CandidateTalentPlan>.Success(new(graph.Order, available, currentEntries, history, pairs, []));

        bool KnownKey(CatalogDefinitionKey key) => stock.TryGetValue((key.Id, key.Version), out var entry) && entry.Key == key;
        bool ActiveKey(CatalogDefinitionKey key) => historicalKeys.TryGetValue(key.Id, out var owned)
            ? owned == key : currentEntries.TryGetValue(key.Id, out var entry) && entry.Key == key;
    }

    internal static (IReadOnlyDictionary<CatalogGate, CatalogGateState> Gates, string[] Diagnostics) Assess(
        TalentDefinition definition, CatalogInventoryEntry entry, VerifiedTalentContext context, SheetState sheet,
        string? eligibilityContext)
    {
        var errors = new List<string>();
        var scope = string.IsNullOrWhiteSpace(eligibilityContext) ? null
            : VerifiedTalentContext.Scope(context.Campaign, context.CandidateId, eligibilityContext);
        var assessment = CatalogGateRules.Assess(entry, context.Evidence, scope);
        foreach (var state in assessment.Gates)
        {
            if (state.Value != CatalogGateState.Confirmed)
                errors.Add($"talent_gate:{state.Key}:{state.Value}");
        }

        if (!assessment.HasGenerationEvidence && errors.Count == 0)
            errors.Add("talent_gate_structure_not_confirmed");
        if (!SheetCatalog.IsPublishedTalent(definition))
            errors.Add("talent_not_published_for_acquisition");
        if (TalentExecutorRules.NeedsAuthorization(definition) && (context.Campaign.TalentExecutorAuthorizations is null
            || !TalentExecutorRules.Authorized(context.Campaign, definition)))
            errors.Add("talent_executor_authorization_required");

        foreach (var requirement in definition.TypedPrerequisites ?? [])
        {
            var state = TalentRequirementRules.Assess(requirement, sheet);
            if (state != TalentRequirementState.Satisfied)
                errors.Add($"talent_typed_requirement:{requirement.Kind}:{state}");
        }

        if (!context.ProspectiveEnergy && ReviewedEnergyFlow.ReservedRevision(definition))
        {
            var gates = new Dictionary<CatalogGate, CatalogGateState>(assessment.Gates)
            {
                [CatalogGate.AutomaticGeneration] = CatalogGateState.Blocked
            };
            errors.Add("talent_energy_generation_not_promoted");
            return (new System.Collections.ObjectModel.ReadOnlyDictionary<CatalogGate, CatalogGateState>(gates), errors.ToArray());
        }
        return (assessment.Gates, errors.ToArray());
    }

    private static bool MatchesHistory(TalentAcquisition owned, TalentDefinition definition) =>
        SheetCatalog.IsPublishedTalent(definition) && owned.Cost == definition.Cost
        && owned.BudgetPotential == definition.Effects?.SingleOrDefault(effect => effect.Kind == TalentEffectKind.AttributeBudgetPotential)?.Value
        && owned.MaxUses == definition.MaxUses && owned.RestRecharge == definition.RestRecharge
        && (owned.RemainingUses is null || owned.MaxUses is { } max && owned.RemainingUses >= 0 && owned.RemainingUses <= max);

    private static (string, string) NormalizePair(string first, string second) =>
        StringComparer.Ordinal.Compare(first, second) <= 0 ? (first, second) : (second, first);

    private static Result<CandidateTalentPlan> BrokenCatalog(params string[] errors) =>
        Result<CandidateTalentPlan>.Success(new([], new(StringComparer.Ordinal), new(StringComparer.Ordinal), [], [], errors));

    private static (TalentDefinition[] Order, string[] Errors) OrderCatalog(TalentDefinition[] current)
    {
        var byId = current.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var missing = current.SelectMany(node => node.Prerequisites.Where(id => !byId.ContainsKey(id))
            .Select(id => $"talent_prerequisite_missing:{node.Id}/{id}")).Distinct().Order(StringComparer.Ordinal).ToArray();
        if (missing.Length != 0)
            return ([], missing);

        var incoming = current.ToDictionary(node => node.Id, node => node.Prerequisites.Distinct(StringComparer.Ordinal).Count(), StringComparer.Ordinal);
        var dependents = current.SelectMany(node => node.Prerequisites.Distinct(StringComparer.Ordinal).Select(id => (id, node.Id)))
            .ToLookup(link => link.id, link => link.Id, StringComparer.Ordinal);
        var ready = new SortedSet<string>(incoming.Where(item => item.Value == 0).Select(item => item.Key), StringComparer.Ordinal);
        var ordered = new List<TalentDefinition>();
        while (ready.Count > 0)
        {
            var id = ready.Min!;
            ready.Remove(id);
            ordered.Add(byId[id]);
            foreach (var dependent in dependents[id])
            {
                if (--incoming[dependent] == 0)
                    ready.Add(dependent);
            }
        }

        return ordered.Count == current.Length ? (ordered.ToArray(), [])
            : ([], incoming.Where(item => item.Value != 0).Select(item => $"talent_cycle_or_cycle_dependency:{item.Key}")
                .Order(StringComparer.Ordinal).ToArray());
    }
}
