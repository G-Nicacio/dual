using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class RacialAssimilationTests
{
    private static readonly SheetChange Advance = new(SheetAction.AdvanceHybridStage,
        Reason: "Assimilação confirmada", TargetHybridStage: HybridStage.Assimilation);

    private static SheetState Accepted() => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Acceptance, "fixture"),
        AscensionUsage = new(8),
        ConventionalAscensionActive = false,
        AscensionRound = new("previous", 8, true),
        AcceptanceCapacities = [new("Fixture racial", "fixture", 200)],
        CurrentHp = 23,
        CurrentEnergy = 17
    };

    [Fact]
    public void AssimilationArchivesFiniteUsageAndPreservesAllOtherDataPrivately()
    {
        var original = Accepted();
        var result = SheetRules.Change(original, Advance, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        var sheet = result.Value!;
        Assert.Equal(original with
        {
            RacialIdentity = original.RacialIdentity! with { Stage = HybridStage.Assimilation },
            AssimilationHistory = new(original.AscensionUsage, original.AscensionRound),
            AscensionUsage = null,
            ConventionalAscensionActive = null,
            AscensionRound = null
        }, sheet);
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Unlimited), AscensionBudgetRules.Describe(sheet));
        Assert.Equal(sheet.AssimilationHistory, SheetRules.Project(sheet, true).Private!.AssimilationHistory);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(sheet, false)));
        Assert.Equal(JsonSerializer.Serialize(sheet), JsonSerializer.Serialize(JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))));
        Assert.Equal(RacialEligibility.Eligible, RacialEligibilityRules.ConventionalVox(sheet.RacialIdentity));
        Assert.Equal(RacialEligibility.Ineligible, RacialEligibilityRules.SolarWeakness(sheet.RacialIdentity));
        Assert.False(AcceptanceCapacityRules.AllowsReference(sheet, "Fixture racial", 200));
    }

    [Fact]
    public void AssimilationRemainsPermanentAcrossRestAndUnknownHistoryIsNotInvented()
    {
        var original = Accepted() with { AscensionUsage = null, ConventionalAscensionActive = null, AscensionRound = null, AcceptanceCapacities = null };
        var result = SheetRules.Change(original, Advance, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        var sheet = result.Value!;
        Assert.Equal(new AssimilationHistory(null, null), sheet.AssimilationHistory);
        Assert.Null(sheet.AcceptanceCapacities);
        Assert.Equal(sheet, AscensionBudgetRules.RestoreApprovedRest(sheet, RestEligibility.Short).Value);
        Assert.Equal(sheet, AscensionBudgetRules.RestoreApprovedRest(sheet, RestEligibility.Long).Value);
        Assert.False(AscensionBudgetRules.PrepareActivation(sheet, "new", 1).IsSuccess);
        Assert.False(AscensionBudgetRules.EndConventionalAscension(sheet).IsSuccess);
        Assert.False(AscensionBudgetRules.SpendCompletedGlobalRound(sheet).IsSuccess);
        Assert.Equal("invalid_ascension_usage", SheetRules.Change(sheet, new(SheetAction.RecordAscensionUsage,
            Reason: "Fixture", AscensionUsage: new(0)), true, [], null).Error);
        Assert.Equal("invalid_assimilation_history", SheetRules.Validate(sheet with { AssimilationHistory = new(new(11), null) }).Error);
        Assert.Equal("invalid_assimilation_history", SheetRules.Validate(original with { AssimilationHistory = new(null, null) }).Error);
    }

    [Fact]
    public void AssimilationRejectsUnauthorizedRepeatedReverseAndPendingTransitions()
    {
        var original = Accepted();
        Assert.Equal("forbidden", SheetRules.Change(original, Advance, false, [], null).Error);
        Assert.Equal("invalid_acceptance_capacities", SheetRules.Change(original, Advance with { AcceptanceCapacities = [] }, true, [], null).Error);
        var active = original with { ConventionalAscensionActive = true, AscensionRound = new("fixture", 1) };
        Assert.Equal("hybrid_stage_transition_pending_ascension", SheetRules.Change(active, Advance, true, [], null).Error);
        Assert.Equal("hybrid_stage_transition_pending_ascension", SheetRules.Change(active with { ConventionalAscensionActive = false }, Advance, true, [], null).Error);
        var assimilated = SheetRules.Change(original, Advance, true, [], null).Value!;
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(assimilated, Advance, true, [], null).Error);
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(assimilated, Advance with { TargetHybridStage = HybridStage.Acceptance }, true, [], null).Error);
    }
}

public sealed partial class ManifestationTransactionTests
{
    [PostgresFact]
    public async Task RacialAssimilationPersistsAndCannotBeUndoneByCheckpoint()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        await f.Execute(CampaignAction.ChangeSheet, f.Caster, sheet: new(SheetAction.RecordRacialIdentity,
            Reason: "Fixture", RacialIdentity: new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Acceptance, "fixture")));
        await f.Execute(CampaignAction.ChangeSheet, f.Caster, sheet: new(SheetAction.RecordAscensionUsage,
            Reason: "Fixture", AscensionUsage: new(8)));
        await f.Execute(CampaignAction.ChangeSheet, f.Caster, sheet: new(SheetAction.RecordInactiveAscension, Reason: "Fixture"));
        var before = await f.Read();
        var original = Assert.Single(before.Characters);
        var command = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.AdvanceHybridStage, Reason: "Fixture", TargetHybridStage: HybridStage.Assimilation));
        var preview = await f.Service.PreviewSheet(f.Campaign, f.Master, command);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(new AssimilationHistory(new(8), null), preview.Value!.Private!.AssimilationHistory);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, command with { ExpectedRevision = original.Revision })).Error);
        var stream = new ProjectionStream("assimilation-reserved");
        Assert.NotNull(stream.Next(await ReadView(f, f.Player.Id)));
        await RejectOutbox(f, command, Snapshot(before));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => f.Service.Execute(f.Campaign, f.Master, command)));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        var evolved = Assert.Single((await f.Read()).Characters);
        Assert.Equal(HybridStage.Assimilation, evolved.Sheet!.RacialIdentity!.Stage);
        Assert.Equal(new AssimilationHistory(new(8), null), evolved.Sheet!.AssimilationHistory);
        Assert.Equal(original.Revision, evolved.Revision);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        await f.AssertRecords(command.CommandId, 1);
        await ExecuteTableCommand(f, new(TableAction.Pause, "Fixture"));
        var paused = await f.Read();
        var correction = new CampaignCommand(Guid.NewGuid(), paused.Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Não desfazer Assimilação", CheckpointRevision: before.Revision));
        Assert.Equal("assimilation_correction_barrier", (await f.Service.PreviewTable(f.Campaign, f.Master, correction)).Error);
        Assert.Equal("assimilation_correction_barrier", (await f.Service.Execute(f.Campaign, f.Master, correction)).Error);
        Assert.Equal(Snapshot(paused), Snapshot(await f.Read()));
    }
}
