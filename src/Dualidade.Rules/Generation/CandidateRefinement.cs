using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum RefinementChange { Attributes, Skills, Masteries, Talents, Equipment, Capabilities, CombinedPackage }
public enum RefinementOutcome { InvalidStart, Evaluated, Improved, NoImprovementFound, OperationLimit, ComparisonInconclusive }

public sealed record CandidateRefinementMove(string Id, RefinementChange Change,
    Func<CandidateBuildPreview, Result<CandidateBuildPreview>> Build);

public sealed record CandidateRefinementResult(RefinementOutcome Outcome, CandidateBuildPreview? Candidate,
    IReadOnlyList<string> Path, decimal? Utility, int Operations, IReadOnlyList<string> Diagnostics);

public static class CandidateRefinement
{
    private sealed record State(CandidateBuildPreview Build, EvaluationAggregate Evaluation, string[] Path);

    // Move adapters rebuild through the existing generators. The trusted constraint is the original recipe's
    // versioned hard-domain check (including constraints not carried in previews, such as inventory pools).
    public static CandidateRefinementResult Search(CandidateBuildPreview initial, CandidateUtilityProfile profile,
        IReadOnlyList<CandidateRefinementMove> moves, Func<CandidateBuildPreview, IReadOnlyList<DimensionMetric>> evaluate,
        Func<CandidateBuildPreview, bool> honorsOriginalRecipe, GenerationSeed seed, string recipeId, ulong slot,
        int operationLimit)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(evaluate);
        ArgumentNullException.ThrowIfNull(honorsOriginalRecipe);
        ArgumentNullException.ThrowIfNull(seed);
        if (operationLimit < 0 || moves.Any(move => move is null || string.IsNullOrWhiteSpace(move.Id)
                || move.Build is null || !Enum.IsDefined(move.Change))
            || moves.Select(move => move.Id).Distinct(StringComparer.Ordinal).Count() != moves.Count
            || !Legal(initial) || !honorsOriginalRecipe(initial))
            return new(RefinementOutcome.InvalidStart, null, [], null, 0, ["invalid_refinement_baseline_or_moves"]);

        var initialEvaluation = CandidateUtility.Evaluate(evaluate(initial), profile);
        if (!initialEvaluation.IsSuccess || initialEvaluation.Value!.Score is null)
            return new(RefinementOutcome.InvalidStart, null, [], null, 0, [initialEvaluation.Error ?? "baseline_utility_incomplete"]);
        var best = new State(initial, initialEvaluation.Value, []);
        if (moves.Count == 0)
            return Finish(RefinementOutcome.Evaluated, best, 0, []);

        var ordered = moves.OrderBy(move => move.Id, StringComparer.Ordinal).ToArray();
        var frontier = new List<State> { best };
        var seen = new HashSet<string>(StringComparer.Ordinal) { Key(initial) };
        var diagnostics = new SortedSet<string>(StringComparer.Ordinal);
        var rng = seed.CreateStream(recipeId, slot, "candidate-refinement-frontier");
        var operations = 0;
        var incomparable = false;
        while (frontier.Count > 0)
        {
            var index = CandidateUtility.SelectIndex(frontier.Select(node => node.Evaluation.Score!.Value).ToArray(), profile.Temperature, rng);
            var pivot = frontier[index];
            frontier.RemoveAt(index);
            foreach (var move in ordered)
            {
                if (operations == operationLimit)
                    return Finish(RefinementOutcome.OperationLimit, best, operations, diagnostics);
                operations++;
                var built = move.Build(pivot.Build);
                var alternative = built.Value;
                if (!built.IsSuccess || alternative is null)
                {
                    diagnostics.Add($"{move.Id}:{built.Error ?? "empty_refinement_move"}");
                    continue;
                }
                if (!Legal(alternative) || !Preserves(initial, alternative) || !honorsOriginalRecipe(alternative))
                {
                    diagnostics.Add($"{move.Id}:candidate_refinement_constraints_unmet");
                    continue;
                }
                if (!seen.Add(Key(alternative)))
                    continue;
                var evaluation = CandidateUtility.Evaluate(evaluate(alternative), profile);
                if (!evaluation.IsSuccess || !MetricAggregation.Comparable(initialEvaluation.Value, evaluation.Value!))
                {
                    incomparable = true;
                    diagnostics.Add($"{move.Id}:candidate_refinement_metrics_incomparable");
                    continue;
                }

                var node = new State(alternative, evaluation.Value!, [.. pivot.Path, move.Id]);
                frontier.Add(node);
                if (node.Evaluation.Score > best.Evaluation.Score)
                    best = node;
            }
        }

        var outcome = best.Path.Length > 0 ? RefinementOutcome.Improved
            : incomparable ? RefinementOutcome.ComparisonInconclusive : RefinementOutcome.NoImprovementFound;
        return Finish(outcome, best, operations, diagnostics);
    }

    internal static bool Legal(CandidateBuildPreview preview) => ReferenceEquals(preview.AssemblyOwner, preview)
        && !preview.HasBlockingDiagnostics && preview.Equipment.Selected is not null && preview.Capabilities.RequiredSatisfied
        && CandidateFoundation.Bind(preview.Foundation.Masteries, preview.Foundation.Talents).IsSuccess;

    internal static bool Preserves(CandidateBuildPreview original, CandidateBuildPreview changed)
    {
        var first = original.Foundation;
        var second = changed.Foundation;
        if (first.CandidateId != second.CandidateId || first.Talents.SourceCampaignId != second.Talents.SourceCampaignId
            || first.Talents.SourceCampaignRevision != second.Talents.SourceCampaignRevision
            || first.Talents.ProspectiveEnergy != second.Talents.ProspectiveEnergy
            || !SameIdentity(first.Attributes.Identity, second.Attributes.Identity)
            || first.Attributes.Potential != second.Attributes.Potential || first.Attributes.EnergyStock != second.Attributes.EnergyStock)
            return false;

        foreach (var before in first.Attributes.Attributes)
        {
            var after = second.Attributes.Attributes.Single(item => item.Allocation.Kind == before.Allocation.Kind);
            var preference = first.Attributes.ResolvedPreferences[before.Allocation.Kind];
            var baseValue = after.Derived.Base;
            if (baseValue < preference.Minimum || baseValue > preference.Maximum
                || preference.Fixed is { } fixedValue && baseValue != fixedValue)
                return false;
            var ordinary = before.NaturalSource is "motor/conventional-natural" or "motor/conventional-natural-reduced";
            if (!ordinary && (before.NaturalSource != after.NaturalSource
                || before.Allocation.NaturalValue != after.Allocation.NaturalValue
                || before.Allocation.NaturalBudgetCost != after.Allocation.NaturalBudgetCost))
                return false;
            if (ordinary && (after.NaturalSource is not ("motor/conventional-natural" or "motor/conventional-natural-reduced")
                || after.Allocation.NaturalValue is < 1 or > 10 || after.Allocation.NaturalBudgetCost != after.Allocation.NaturalValue))
                return false;
        }

        foreach (var skill in first.Skills.Skills)
        {
            var next = second.Skills.Skills.Single(item => item.Allocation.Id == skill.Allocation.Id);
            if (skill.Allocation.ExternalBonus != next.Allocation.ExternalBonus || skill.BonusSource != next.BonusSource
                || skill.CognitivelyIneligible != next.CognitivelyIneligible
                || skill.PurchaseSource == "recipe/fixed" && skill.Allocation.Points != next.Allocation.Points)
                return false;
        }
        if (!first.Talents.Talents.Where(talent => talent.Historical).SequenceEqual(second.Talents.Talents.Where(talent => talent.Historical)))
            return false;
        if (!first.Masteries.HistoricalEvidence.OrderBy(item => item.Progress.GroupId, StringComparer.Ordinal)
            .SequenceEqual(second.Masteries.HistoricalEvidence.OrderBy(item => item.Progress.GroupId, StringComparer.Ordinal)))
            return false;
        var items = original.Equipment.Selected!.Items;
        var nextItems = changed.Equipment.Selected!.Items;
        if (!items.Where(item => item.ExclusiveStockKey is not null).Select(item => (item.ExclusiveStockKey, item.Pin)).ToHashSet()
            .SetEquals(nextItems.Where(item => item.ExclusiveStockKey is not null).Select(item => (item.ExclusiveStockKey, item.Pin))))
            return false;
        if (items.Any(item => item.OffensiveAttribute is { Locked: true } attribute
            && !nextItems.Any(next => next.Slot == item.Slot && next.Pin == item.Pin && next.OffensiveAttribute?.Chosen == attribute.Chosen)))
            return false;
        return original.Capabilities.Capabilities.Where(capability => capability.Required && capability.Selected)
            .All(capability => changed.Capabilities.Capabilities.Any(item => item.Selected && item.Pin == capability.Pin));
    }

    private static bool SameIdentity(ResolvedCandidateIdentity a, ResolvedCandidateIdentity b) =>
        a.RealIdentity == b.RealIdentity && a.ApparentRace == b.ApparentRace && a.Class == b.Class && a.Level == b.Level
        && a.Cap == b.Cap && a.NarrativeThreat == b.NarrativeThreat && a.Exceptions == b.Exceptions
        && a.Innate == b.Innate && a.Relic == b.Relic && a.VerifiedRelicLoss == b.VerifiedRelicLoss
        && a.PermanentAssimilation == b.PermanentAssimilation && a.AscensionBudget == b.AscensionBudget
        && a.RacialAccess == b.RacialAccess
        && (a.AcceptanceCapacities is null) == (b.AcceptanceCapacities is null)
        && (a.AcceptanceCapacities ?? []).SequenceEqual(b.AcceptanceCapacities ?? []);

    private static string Key(CandidateBuildPreview preview) => JsonSerializer.Serialize(new
    {
        preview.Foundation.Attributes.Attributes,
        preview.Foundation.Attributes.EffectivePotential,
        preview.Foundation.Skills.Skills,
        preview.Foundation.Masteries.Masteries,
        preview.Foundation.Talents.Talents,
        preview.Equipment.Selected,
        preview.Resources,
        preview.Capabilities.Knowledge,
        preview.Capabilities.Capabilities,
        preview.Capabilities.Narrative
    });

    private static CandidateRefinementResult Finish(RefinementOutcome outcome, State best, int count, IEnumerable<string> diagnostics) =>
        new(outcome, best.Build, Array.AsReadOnly(best.Path), best.Evaluation.Score, count, Array.AsReadOnly(diagnostics.ToArray()));
}
