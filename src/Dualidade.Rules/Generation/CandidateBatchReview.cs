using System.Collections.ObjectModel;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum BatchReviewAction { Favorite, Unfavorite, Select, Unselect, Discard, Restore }
public sealed record BatchReviewItem(string CandidateId, string RecipeId, ulong Slot, BatchSlotStatus Status,
    bool Favorite = false, bool Selected = false, bool Discarded = false);
public sealed record BatchChoiceFilter(string AxisId, string ChoiceId);
public sealed record BatchReviewFilter(string? RecipeId = null, BatchSlotStatus? Status = null,
    IReadOnlyList<BatchChoiceFilter>? Choices = null, bool FavoritesOnly = false, bool SelectedOnly = false,
    bool IncludeDiscarded = false);

// A local review snapshot, not an authenticated GM session or a persistence command.
// All transitions return a new snapshot. Neither filtering nor selecting removes candidates from the original batch.
public sealed class CandidateBatchReview
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> choices;

    private CandidateBatchReview(string batchId, BatchReviewItem[] items,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> choices)
    {
        BatchId = batchId;
        Items = Array.AsReadOnly(items);
        this.choices = choices;
    }

    public string BatchId { get; }
    public IReadOnlyList<BatchReviewItem> Items { get; }

    public static Result<CandidateBatchReview> Create<T>(CandidateBatchResult<T> batch) where T : class
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.Rows.Count == 0 || batch.Rows.Any(row => row is null || row.Slot is null || row.Attempt is null
            || string.IsNullOrWhiteSpace(row.Slot.CandidateId) || string.IsNullOrWhiteSpace(row.Slot.RecipeId)
            || string.IsNullOrWhiteSpace(row.Slot.BatchId) || !Enum.IsDefined(row.Attempt.Status)
            || (row.Attempt.Status == BatchSlotStatus.Ready) != (row.Attempt.Value is not null)))
            return Result<CandidateBatchReview>.Fail("invalid_batch_review_snapshot");
        var batchId = batch.Rows[0].Slot.BatchId;
        if (batch.Rows.Any(row => row.Slot.BatchId != batchId)
            || batch.Rows.Select(row => row.Slot.CandidateId).Distinct(StringComparer.Ordinal).Count() != batch.Rows.Count
            || batch.Rows.Select(row => (row.Slot.RecipeId, row.Slot.Slot)).Distinct().Count() != batch.Rows.Count)
            return Result<CandidateBatchReview>.Fail("invalid_batch_review_snapshot");
        var items = batch.Rows.Select(row => new BatchReviewItem(row.Slot.CandidateId, row.Slot.RecipeId,
            row.Slot.Slot, row.Attempt.Status)).OrderBy(row => row.RecipeId, StringComparer.Ordinal).ThenBy(row => row.Slot).ToArray();
        var choices = batch.Rows.ToDictionary(row => row.Slot.CandidateId, row =>
            (IReadOnlyDictionary<string, string>)new ReadOnlyDictionary<string, string>(row.Slot.Choice?.Choices
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ?? new Dictionary<string, string>(StringComparer.Ordinal)), StringComparer.Ordinal);
        return Result<CandidateBatchReview>.Success(new(batchId, items, new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(choices)));
    }

    public Result<IReadOnlyList<BatchReviewItem>> Filter(BatchReviewFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var requested = filter.Choices ?? [];
        if (filter.RecipeId is not null && string.IsNullOrWhiteSpace(filter.RecipeId)
            || filter.Status.HasValue && !Enum.IsDefined(filter.Status.Value)
            || requested.Any(choice => choice is null || string.IsNullOrWhiteSpace(choice.AxisId) || string.IsNullOrWhiteSpace(choice.ChoiceId))
            || requested.Select(choice => choice.AxisId).Distinct(StringComparer.Ordinal).Count() != requested.Count)
            return Result<IReadOnlyList<BatchReviewItem>>.Fail("invalid_batch_review_filter");
        var rows = Items.Where(item => (filter.IncludeDiscarded || !item.Discarded)
            && (filter.RecipeId is null || item.RecipeId == filter.RecipeId)
            && (!filter.Status.HasValue || item.Status == filter.Status.Value)
            && (!filter.FavoritesOnly || item.Favorite) && (!filter.SelectedOnly || item.Selected)
            && requested.All(choice => choices[item.CandidateId].TryGetValue(choice.AxisId, out var value) && value == choice.ChoiceId));
        return Result<IReadOnlyList<BatchReviewItem>>.Success(Array.AsReadOnly(rows.ToArray()));
    }

    // Explicit multi-selection is atomic at the preview level. A ranking alone never calls this method.
    public Result<CandidateBatchReview> Apply(BatchReviewAction action, IReadOnlyList<string> candidateIds)
    {
        ArgumentNullException.ThrowIfNull(candidateIds);
        if (!Enum.IsDefined(action) || candidateIds.Count == 0 || candidateIds.Any(string.IsNullOrWhiteSpace)
            || candidateIds.Distinct(StringComparer.Ordinal).Count() != candidateIds.Count)
            return Result<CandidateBatchReview>.Fail("invalid_batch_review_action");
        var ids = candidateIds.ToHashSet(StringComparer.Ordinal);
        var targets = Items.Where(item => ids.Contains(item.CandidateId)).ToArray();
        if (targets.Length != ids.Count)
            return Result<CandidateBatchReview>.Fail("batch_review_unknown_candidate");
        if (action == BatchReviewAction.Select && targets.Any(item => item.Discarded || item.Status != BatchSlotStatus.Ready))
            return Result<CandidateBatchReview>.Fail("batch_review_candidate_not_selectable");
        if (action == BatchReviewAction.Favorite && targets.Any(item => item.Discarded))
            return Result<CandidateBatchReview>.Fail("batch_review_candidate_discarded");
        var updated = Items.Select(item => !ids.Contains(item.CandidateId) ? item : action switch
        {
            BatchReviewAction.Favorite => item with { Favorite = true },
            BatchReviewAction.Unfavorite => item with { Favorite = false },
            BatchReviewAction.Select => item with { Selected = true },
            BatchReviewAction.Unselect => item with { Selected = false },
            BatchReviewAction.Discard => item with { Discarded = true, Favorite = false, Selected = false },
            BatchReviewAction.Restore => item with { Discarded = false },
            _ => item
        }).ToArray();
        return Result<CandidateBatchReview>.Success(new(BatchId, updated, choices));
    }

    // This is a proposed set of IDs only; the authenticated transaction must revalidate all of them in G09-10.
    public Result<IReadOnlyList<string>> ProposedConfirmation()
    {
        var ids = Items.Where(item => item.Selected).Select(item => item.CandidateId).ToArray();
        return ids.Length == 0 ? Result<IReadOnlyList<string>>.Fail("batch_review_empty_selection")
            : Result<IReadOnlyList<string>>.Success(Array.AsReadOnly(ids));
    }
}
