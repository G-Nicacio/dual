using System.Text.Json;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateBatchReviewTests
{
    private static CandidateBatchResult<string> Batch() => CandidateBatch.Generate<string>("batch",
        CandidateAttributeGenerationTests.Seed(), [new("a", 2), new("b", 1)], 3, slot => slot.RecipeId == "b"
            ? new(BatchSlotStatus.Blocked, null, ["fixture-secret"])
            : new(BatchSlotStatus.Ready, "private-payload", [])).Value!;

    [Fact]
    public void ReviewKeepsAllRowsAndFilteringDoesNotChangeSelectionOrPopulation()
    {
        var batch = Batch();
        var original = CandidateBatchReview.Create(batch).Value!;
        var id = original.Items[0].CandidateId;
        var favorite = original.Apply(BatchReviewAction.Favorite, [id]).Value!;
        var selected = favorite.Apply(BatchReviewAction.Select, [id]).Value!;
        Assert.False(original.Items[0].Favorite);
        Assert.False(favorite.Items[0].Selected);
        Assert.Equal(id, Assert.Single(selected.Filter(new(FavoritesOnly: true)).Value!).CandidateId);
        Assert.Equal(id, Assert.Single(selected.ProposedConfirmation().Value!));
        Assert.Single(selected.Filter(new(Status: BatchSlotStatus.Blocked)).Value!);
        Assert.Equal(3, selected.Items.Count);
        Assert.Equal(3, batch.Requested);
    }

    [Fact]
    public void SelectionRejectsUnknownAndFailedRowsAtomically()
    {
        var review = CandidateBatchReview.Create(Batch()).Value!;
        var valid = review.Items[0].CandidateId;
        var failed = review.Items[2].CandidateId;
        Assert.Equal("batch_review_candidate_not_selectable", review.Apply(BatchReviewAction.Select, [valid, failed]).Error);
        Assert.Equal("batch_review_unknown_candidate", review.Apply(BatchReviewAction.Select, [valid, "other-batch"]).Error);
        Assert.Equal("invalid_batch_review_action", review.Apply(BatchReviewAction.Select, [valid, valid]).Error);
        Assert.Equal("batch_review_empty_selection", review.ProposedConfirmation().Error);
    }

    [Fact]
    public void DiscardIsReversibleButDoesNotRestorePriorSelection()
    {
        var original = CandidateBatchReview.Create(Batch()).Value!;
        var id = original.Items[0].CandidateId;
        var review = original.Apply(BatchReviewAction.Favorite, [id]).Value!.Apply(BatchReviewAction.Select, [id]).Value!;
        var discarded = review.Apply(BatchReviewAction.Discard, [id]).Value!;
        Assert.Equal(2, discarded.Filter(new()).Value!.Count);
        Assert.Equal(3, discarded.Filter(new(IncludeDiscarded: true)).Value!.Count);
        Assert.Equal("batch_review_candidate_not_selectable", discarded.Apply(BatchReviewAction.Select, [id]).Error);
        var restored = discarded.Apply(BatchReviewAction.Restore, [id]).Value!;
        Assert.False(restored.Items[0].Favorite);
        Assert.False(restored.Items[0].Selected);
        Assert.Equal(3, restored.Filter(new()).Value!.Count);
        Assert.True(review.Items[0].Selected);
    }

    [Fact]
    public void PlannedChoiceFiltersDoNotImputeMissingChoiceOrMutateFrequencies()
    {
        var domain = FiniteConditioning.Build([new("race", [new("human", 1), new("demon", 1)])], []);
        var batch = CandidateBatch.Generate<string>("b", CandidateAttributeGenerationTests.Seed(),
            [new("a", 4, domain, [new("race", "human", 2), new("race", "demon", 2)]), new("b", 1)], 5,
            _ => new(BatchSlotStatus.Ready, "value", [])).Value!;
        var review = CandidateBatchReview.Create(batch).Value!;
        Assert.Equal(2, review.Filter(new(Choices: [new("race", "human")])).Value!.Count);
        Assert.Equal(2, review.Filter(new(Choices: [new("race", "demon")])).Value!.Count);
        Assert.Equal(5, review.Filter(new()).Value!.Count);
        Assert.Contains(new BatchFrequency("a", "race", "human", 2, 2), CandidateBatchStatistics.Frequencies(batch));
        Assert.Equal("invalid_batch_review_filter", review.Filter(new(Choices: [new("race", "human"), new("race", "demon")])).Error);
    }

    [Fact]
    public void DuplicateOrMixedBatchIdentityCannotCreateAReview()
    {
        var batch = Batch();
        Assert.Equal("invalid_batch_review_snapshot", CandidateBatchReview.Create(batch with { Rows = [batch.Rows[0], batch.Rows[0]] }).Error);
        var foreign = batch.Rows[1] with { Slot = batch.Rows[1].Slot with { BatchId = "other" } };
        Assert.Equal("invalid_batch_review_snapshot", CandidateBatchReview.Create(batch with { Rows = [batch.Rows[0], foreign] }).Error);
    }

    [Fact]
    public void ExportUsesRestrictedProjectionAndEscapesFormulaAndCsvDelimiters()
    {
        BatchExportRow[] rows = [new("=1+1", "  @SUM(1,2)\"\ntext", BatchSlotStatus.Ready, true, false, false),
            new("ordinary", "recipe", BatchSlotStatus.Blocked, false, false, false)];
        var csv = CandidateBatchExport.Csv(rows);
        Assert.Contains("\"'=1+1\"", csv);
        Assert.Contains("\"'  @SUM(1,2)\"\"\ntext\"", csv);
        using var json = JsonDocument.Parse(CandidateBatchExport.Json(rows));
        Assert.Equal("=1+1", json.RootElement[0].GetProperty("CandidateId").GetString());
        Assert.Equal("Ready", json.RootElement[0].GetProperty("Status").GetString());
        Assert.Equal(6, json.RootElement[0].EnumerateObject().Count());
        Assert.Throws<ArgumentException>(() => CandidateBatchExport.Csv([rows[0], rows[0]]));
        Assert.Throws<ArgumentException>(() => CandidateBatchExport.Json([rows[1] with { Selected = true }]));
    }

    [Fact]
    public void ExplicitWeightedFreeAxesPreserveQuotasAndRespectConditionalWeights()
    {
        var domain = FiniteConditioning.Build([new("race", [new("human", 1), new("demon", 1)]),
            new("role", [new("a", 1), new("b", 3), new("zero", 0)])],
            [new("demon-b", choices => choices["race"] != "demon" || choices["role"] == "b")]);
        var recipe = new CandidateBatchRecipe("r", 400, domain, [new("race", "human", 300), new("race", "demon", 100)],
            FreeAxisPolicy: BatchFreeAxisPolicy.ConditionalWeighted);
        CandidateBatchResult<string> Generate(CandidateBatchRecipe input) => CandidateBatch.Generate<string>("b",
            CandidateAttributeGenerationTests.Seed(), [input], 400, _ => new(BatchSlotStatus.Ready, "value", [])).Value!;
        var batch = Generate(recipe);
        Assert.Equal(400, batch.Ready);
        Assert.Equal(BatchFreeAxisPolicy.ConditionalWeighted, Assert.Single(batch.Compositions).FreeAxisPolicy);
        var humans = batch.Rows.Where(row => row.Slot.Choice!.Choices["race"] == "human").ToArray();
        Assert.Equal(300, humans.Length);
        Assert.InRange(humans.Count(row => row.Slot.Choice!.Choices["role"] == "a"), 40, 115);
        Assert.All(batch.Rows.Where(row => row.Slot.Choice!.Choices["race"] == "demon"), row => Assert.Equal("b", row.Slot.Choice!.Choices["role"]));
        Assert.DoesNotContain(batch.Rows, row => row.Slot.Choice!.Choices["role"] == "zero");
        Assert.Equal(batch.Rows.Select(row => row.Slot.Choice!.Choices["role"]), Generate(recipe).Rows.Select(row => row.Slot.Choice!.Choices["role"]));
        Assert.Equal(batch.Rows.Select(row => row.Slot.Choice!.Choices["race"]),
            Generate(recipe with { FreeAxisPolicy = BatchFreeAxisPolicy.CanonicalWitness }).Rows.Select(row => row.Slot.Choice!.Choices["race"]));
    }

    [Fact]
    public void WeightedFreeAxisPolicyWithoutExactQuotasIsRejectedBeforeGeneration()
    {
        var result = CandidateBatch.Generate<string>("b", CandidateAttributeGenerationTests.Seed(),
            [new("r", 1, FreeAxisPolicy: BatchFreeAxisPolicy.ConditionalWeighted)], 1,
            _ => throw new InvalidOperationException("builder must not run"));
        Assert.Equal("invalid_batch_recipe", result.Error);
    }
}
