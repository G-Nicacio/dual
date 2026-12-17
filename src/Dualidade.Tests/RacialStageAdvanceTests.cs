using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class RacialStageAdvanceTests
{
    private static readonly RacialIdentity Identity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic,
        HybridStage.Conflict, "RESERVED_STAGE_ADVANCE_FIXTURE");
    private static readonly SheetChange Advance = new(SheetAction.AdvanceHybridStage, Reason: "Evolução confirmada",
        TargetHybridStage: HybridStage.Coexistence);

    [Fact]
    public void ConflictToCoexistencePreservesSpentRoundsAndAllOtherSheetData()
    {
        foreach (var usage in new AscensionUsage?[] { null, new(0), new(2), new(3) })
        {
            var original = SheetRules.Create() with
            {
                RacialIdentity = Identity,
                AscensionUsage = usage,
                CurrentHp = 23,
                CurrentEnergy = 17
            };
            var result = SheetRules.Change(original, Advance, true, [], null);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(original with { RacialIdentity = Identity with { Stage = HybridStage.Coexistence } }, result.Value);
            Assert.Equal(new AscensionBudget(AscensionBudgetKind.Finite, 6, usage is null ? null : 6 - usage.SpentRounds),
                AscensionBudgetRules.Describe(result.Value!));
            Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(result.Value!, false)));
        }
    }

    [Fact]
    public void UnawarenessToConflictDoesNotInventUsageOrCurrentForm()
    {
        var original = SheetRules.Create() with
        {
            RacialIdentity = Identity with { Stage = HybridStage.Unawareness },
            CurrentHp = 23,
            CurrentEnergy = 17
        };
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Manual), AscensionBudgetRules.Describe(original));
        var change = Advance with { TargetHybridStage = HybridStage.Conflict };
        var result = SheetRules.Change(original, change, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(original with { RacialIdentity = Identity }, result.Value);
        Assert.Equal(new AscensionBudget(AscensionBudgetKind.Finite, 3), AscensionBudgetRules.Describe(result.Value!));
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(result.Value!, false)));
        Assert.Equal("forbidden", SheetRules.Change(original, change, false, [], null).Error);
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(original, Advance, true, [], null).Error);
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(result.Value!, change, true, [], null).Error);
    }

    [Fact]
    public void InitialEvolutionDoesNotInferUnawarenessFromMissingStageOrAcceptInvalidCounter()
    {
        var original = SheetRules.Create() with { RacialIdentity = Identity with { Stage = null } };
        var change = Advance with { TargetHybridStage = HybridStage.Conflict };
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(original, change, true, [], null).Error);
        var invalid = original with { RacialIdentity = Identity with { Stage = HybridStage.Unawareness }, AscensionUsage = new(0) };
        Assert.Equal("invalid_ascension_usage", SheetRules.Change(invalid, change, true, [], null).Error);
    }

    [Fact]
    public void EvolutionRejectsUnauthorizedMixedAndUnsupportedTransitions()
    {
        var original = SheetRules.Create() with { RacialIdentity = Identity, AscensionUsage = new(2) };
        Assert.Equal("forbidden", SheetRules.Change(original, Advance, false, [], null).Error);
        Assert.Equal("invalid_hybrid_stage_change", SheetRules.Change(original, Advance with { CurrentHp = 1 }, true, [], null).Error);
        Assert.Equal("invalid_hybrid_stage_change", SheetRules.Change(original, Advance with { Reason = null }, true, [], null).Error);
        Assert.Equal("invalid_hybrid_stage_change", SheetRules.Change(original, Advance with { TargetHybridStage = null }, true, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(original, new(SheetAction.Configure, TargetHybridStage: HybridStage.Coexistence), true, [], null).Error);
        foreach (var target in new[] { HybridStage.Unawareness, HybridStage.Conflict, HybridStage.Acceptance, HybridStage.Assimilation })
            Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(original, Advance with { TargetHybridStage = target }, true, [], null).Error);
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(original with { RacialIdentity = null, AscensionUsage = null }, Advance, true, [], null).Error);
        var evolved = SheetRules.Change(original, Advance, true, [], null).Value!;
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(evolved, Advance, true, [], null).Error);
        Assert.Equal(Advance, JsonSerializer.Deserialize<SheetChange>(JsonSerializer.Serialize(Advance)));
        Assert.DoesNotContain("TargetHybridStage", JsonSerializer.Serialize(new SheetChange(SheetAction.Initialize)));
    }

    [Fact]
    public void EvolutionCannotEraseActiveOrPendingAscensionAndRetainsDebitedEvidence()
    {
        var original = SheetRules.Create() with
        {
            RacialIdentity = Identity,
            AscensionUsage = new(2),
            ConventionalAscensionActive = true,
            AscensionRound = new("encounter", 3)
        };
        Assert.Equal("hybrid_stage_transition_pending_ascension", SheetRules.Change(original, Advance, true, [], null).Error);
        var ended = AscensionBudgetRules.EndConventionalAscension(original).Value!;
        Assert.Equal("hybrid_stage_transition_pending_ascension", SheetRules.Change(ended, Advance, true, [], null).Error);
        var debited = AscensionBudgetRules.DebitRecordedRound(ended, "encounter", 3).Value!;
        var result = SheetRules.Change(debited, Advance, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(debited with { RacialIdentity = Identity with { Stage = HybridStage.Coexistence } }, result.Value);
        Assert.Equal(3, AscensionBudgetRules.Describe(result.Value!).RemainingRounds);
    }
}

public sealed partial class ManifestationTransactionTests
{
    [PostgresFact]
    public async Task RacialStageAdvancePreservesBudgetPrivacyAndReceipts()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var before = await f.Read();
        var identity = new RacialIdentity(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Conflict, "Fixture");
        var record = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.RecordRacialIdentity, Reason: "Origem confirmada", RacialIdentity: identity));
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, record)).IsSuccess);
        var afterIdentity = await f.Read();
        var usage = new CampaignCommand(Guid.NewGuid(), afterIdentity.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.RecordAscensionUsage, Reason: "Uso confirmado", AscensionUsage: new(2)));
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, usage)).IsSuccess);
        var ready = await f.Read();
        var original = Assert.Single(ready.Characters);
        var snapshot = Snapshot(ready);
        var stream = new ProjectionStream("racial-stage-advance");
        Assert.NotNull(stream.Next(await ReadView(f, f.Player.Id)));
        var input = new CampaignCommand(Guid.NewGuid(), ready.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.AdvanceHybridStage, Reason: "Coexistência confirmada", TargetHybridStage: HybridStage.Coexistence));
        var preview = await f.Service.PreviewSheet(f.Campaign, f.Master, input);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(HybridStage.Coexistence, preview.Value!.Private!.RacialIdentity!.Stage);
        Assert.Equal(new AscensionUsage(2), preview.Value!.Private!.AscensionUsage);
        var playerInput = input with { ExpectedRevision = original.Revision };
        Assert.Equal("forbidden", (await f.Service.PreviewSheet(f.Campaign, f.Player, playerInput)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, playerInput)).Error);
        Assert.Equal(snapshot, Snapshot(await f.Read()));
        await RejectOutbox(f, input, snapshot);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, input)));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        var final = await f.Read();
        var evolved = Assert.Single(final.Characters);
        Assert.Equal(ready.Revision + 1, final.Revision);
        Assert.Equal(original.Revision, evolved.Revision);
        Assert.Equal(JsonSerializer.Serialize(original.Sheet! with { RacialIdentity = identity with { Stage = HybridStage.Coexistence } }),
            JsonSerializer.Serialize(evolved.Sheet));
        Assert.Equal(4, AscensionBudgetRules.Describe(evolved.Sheet!).RemainingRounds);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        Assert.Equal("stale_revision", (await f.Service.Execute(f.Campaign, f.Master, input with { CommandId = Guid.NewGuid() })).Error);
        await f.AssertRecords(input.CommandId, 1);
        Assert.Equal(Snapshot(final), Snapshot(await f.Read()));
    }
}
