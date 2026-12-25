using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateBatchTests
{
    private static GenerationSeed Seed() => CandidateAttributeGenerationTests.Seed();
    private static ConditionedDomain Domain() => FiniteConditioning.Build(
        [new("race", [new("human", 7), new("demon", 3)])], []);

    private static CandidateBatchAttempt<string> Draw(CandidateBatchSlot slot) =>
        new(BatchSlotStatus.Ready, slot.Seed.CreateStream(slot.RecipeId, slot.Slot, "test").NextUInt64().ToString("X16"), []);

    [Fact]
    public void CompositeRecipesKeepStableSlotsDespiteReorderingAndPartialFailure()
    {
        CandidateBatchRecipe[] recipes = [new("b", 3, Domain()), new("a", 2)];
        var a = CandidateBatch.Generate<string>("batch", Seed(), recipes, 5, Draw).Value!;
        var b = CandidateBatch.Generate<string>("batch", Seed(), recipes.Reverse().ToArray(), 5, slot =>
            slot.RecipeId == "a" && slot.Slot == 0 ? new(BatchSlotStatus.Blocked, null, ["fixture"]) : Draw(slot)).Value!;
        Assert.Equal(5, b.Requested);
        Assert.Equal(4, b.Ready);
        Assert.False(b.AllReady);
        Assert.Equal(a.Rows.Select(row => row.Slot.CandidateId), b.Rows.Select(row => row.Slot.CandidateId));
        Assert.Equal(a.Rows.Skip(1).Select(row => row.Attempt.Value), b.Rows.Skip(1).Select(row => row.Attempt.Value));
        Assert.Equal(a.Rows.Skip(1).Select(row => row.Slot.Choice?.Choices["race"]), b.Rows.Skip(1).Select(row => row.Slot.Choice?.Choices["race"]));
    }

    [Fact]
    public void ExactQuotaIsAPlanAndFailedSlotsAreNotReplaced()
    {
        var recipe = new CandidateBatchRecipe("r", 10, Domain(), [new("race", "human", 7), new("race", "demon", 3)]);
        var batch = CandidateBatch.Generate<string>("b", Seed(), [recipe], 10, slot => slot.Choice!.Choices["race"] == "demon"
            ? new(BatchSlotStatus.Blocked, null, ["fixture"]) : Draw(slot)).Value!;
        var plan = Assert.Single(batch.Compositions);
        Assert.Equal(BatchCompositionMode.ExactWitness, plan.Mode);
        Assert.Equal(FiniteSearchStatus.ValidDomain, plan.PlanningStatus);
        Assert.Equal(7, batch.Ready);
        var frequencies = CandidateBatchStatistics.Frequencies(batch);
        Assert.Contains(new BatchFrequency("r", "race", "human", 7, 7), frequencies);
        Assert.Contains(new BatchFrequency("r", "race", "demon", 3, 0), frequencies);
        var replay = CandidateBatch.Generate<string>("b", Seed(), [recipe], 10, Draw).Value!;
        Assert.Equal(batch.Rows.Select(row => row.Slot.Choice!.Choices["race"]), replay.Rows.Select(row => row.Slot.Choice!.Choices["race"]));
    }

    [Fact]
    public void ImpossibleCompositionDoesNotConsumeAnotherRecipesSlots()
    {
        var domain = FiniteConditioning.Build([new("race", [new("human", 7), new("demon", 3)])],
            [new("human-only", choices => choices["race"] == "human")]);
        var batch = CandidateBatch.Generate<string>("b", Seed(), [new("a", 10, domain, [new("race", "human", 7), new("race", "demon", 3)]),
            new("b", 1)], 11, slot => { Assert.Equal("b", slot.RecipeId); return Draw(slot); }).Value!;
        Assert.Equal(1, batch.Ready);
        Assert.All(batch.Rows.Take(10), row => Assert.Equal(BatchSlotStatus.InfeasibleInContext, row.Attempt.Status));
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, batch.Compositions[0].PlanningStatus);
    }

    [Fact]
    public void LimitsAndInvalidRecipesAreCheckedBeforeBuilderRuns()
    {
        var calls = 0;
        CandidateBatchAttempt<string> Build(CandidateBatchSlot slot) { calls++; return Draw(slot); }
        Assert.Equal("batch_slot_limit", CandidateBatch.Generate<string>("b", Seed(), [new("a", 5)], 4, Build).Error);
        Assert.Equal("invalid_batch_recipe", CandidateBatch.Generate<string>("b", Seed(), [new("a", 1), new("a", 1)], 4, Build).Error);
        Assert.Equal(0, calls);
        var limited = CandidateBatch.Generate<string>("b", Seed(), [new("a", 3, Domain(), [new("race", "human", 3)], 1)], 4, Build).Value!;
        Assert.All(limited.Rows, row => Assert.Equal(BatchSlotStatus.ComputationalLimit, row.Attempt.Status));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void FullSyntheticPipelineBindsFourBudgetsAndPreservesIndividualIds()
    {
        var campaign = Campaign(Node("complete", 4));
        var initial = System.Text.Json.JsonSerializer.Serialize(campaign);
        var batch = CandidateBatchBuild.Generate("b", Seed(), [new("r", 2)], 2, slot => Input(slot, campaign), (_, _) => true);
        Assert.True(batch.IsSuccess, batch.Error);
        Assert.True(batch.Value!.AllReady, string.Join(";", batch.Value!.Rows.SelectMany(row => row.Attempt.Diagnostics)));
        foreach (var row in batch.Value!.Rows)
        {
            var preview = row.Attempt.Value!;
            Assert.Equal(new SheetSpent(120, 18, 2, 4), preview.Foundation.Spent);
            Assert.Equal(preview.Resources.HpMaximum, preview.Resources.CurrentHp);
            Assert.False(preview.HasBlockingDiagnostics);
        }
        Assert.Equal(initial, System.Text.Json.JsonSerializer.Serialize(campaign));
        var first = batch.Value!.Rows[0].Attempt.Value!;
        var second = batch.Value!.Rows[1].Attempt.Value!;
        Assert.Equal(BatchSlotStatus.Blocked, CandidateBatchBuild.Alternative(first, second, _ => true).Status);
        Assert.Equal(BatchSlotStatus.Ready, CandidateBatchBuild.Alternative(first, first, _ => true).Status);
        Assert.Equal(BatchSlotStatus.Blocked, CandidateBatchBuild.Alternative(first, first, _ => false).Status);
    }

    [Fact]
    public void IdentityMismatchIsRejectedBeforeGeneration()
    {
        var batch = CandidateBatchBuild.Generate("b", Seed(), [new("r", 1, Domain())], 1,
            slot => Input(slot, Campaign(Node("complete", 4))), (_, _) => false).Value!;
        Assert.Equal(BatchSlotStatus.InvalidConfiguration, Assert.Single(batch.Rows).Attempt.Status);
    }

    [Fact]
    public void TenThousandLogicalSlotsDoNotDropOrDuplicateAddresses()
    {
        var batch = CandidateBatch.Generate<string>("scale", Seed(), [new("r", 10_000)], 10_000, Draw).Value!;
        Assert.Equal(10_000, batch.Ready);
        Assert.Equal(10_000, batch.Rows.Select(row => row.Slot.CandidateId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(9999UL, batch.Rows[^1].Slot.Slot);
    }

    internal static CandidateBatchBuildInput Input(CandidateBatchSlot slot, CampaignState campaign)
    {
        var context = Context(campaign);
        var evidence = context.Evidence.Select(item => item.Gate == CatalogGate.EligibilityAndKnowledge
            ? item with { Context = VerifiedTalentContext.Scope(campaign, slot.CandidateId, context.EligibilityContext) } : item).ToArray();
        return new(new(slot.CandidateId, RacialOrigin.Human, CharacterClass.Martial, 1), new(1, FixedEnergyStock: 10000), new(),
            new(), CandidateMasteryGenerationTests.Authority() with { CandidateId = slot.CandidateId }, new(),
            context with { CandidateId = slot.CandidateId, Evidence = evidence }, new([]),
            new(campaign, slot.CandidateId, "fixture", [], [], 2), new(), new([]),
            new(campaign, slot.CandidateId, "fixture", [], [], new([])));
    }
}
