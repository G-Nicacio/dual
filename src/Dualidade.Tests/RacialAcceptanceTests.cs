using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class RacialAcceptanceTests
{
    private static SheetState Original() => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Coexistence, "fixture"),
        AscensionUsage = new(4),
        ConventionalAscensionActive = false,
        AscensionRound = new("previous", 1, true),
        CurrentHp = 23,
        CurrentEnergy = 17
    };
    private static readonly AcceptanceCapacity Fixed = new("Hartowanie", "D08", 200);
    private static readonly AcceptanceCapacity Variable = new("Odbicie", "Catálogo §6", VariableReference: true);
    private static SheetChange Advance(AcceptanceCapacity[]? choices) => new(SheetAction.AdvanceHybridStage,
        Reason: "Aceitação confirmada", TargetHybridStage: HybridStage.Acceptance, AcceptanceCapacities: choices);

    [Fact]
    public void AcceptancePreservesSpentAndResourcesAndRecordsExplicitChoicesPrivately()
    {
        var original = Original();
        foreach (AcceptanceCapacity[] choices in new AcceptanceCapacity[][] { [], [Fixed], [Fixed, Variable] })
        {
            var evolved = SheetRules.Change(original, Advance(choices), true, [], null);
            Assert.True(evolved.IsSuccess, evolved.Error);
            var sheet = evolved.Value!;
            Assert.Equal(JsonSerializer.Serialize(original with
            {
                RacialIdentity = original.RacialIdentity! with { Stage = HybridStage.Acceptance },
                AcceptanceCapacities = choices
            }), JsonSerializer.Serialize(sheet));
            Assert.Equal(new AscensionBudget(AscensionBudgetKind.Finite, 10, 6), AscensionBudgetRules.Describe(sheet));
            Assert.Equal(choices, SheetRules.Project(sheet, true).Private!.AcceptanceCapacities!);
            Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(sheet, false)));
            Assert.Equal(JsonSerializer.Serialize(sheet), JsonSerializer.Serialize(JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))));
        }
    }

    [Fact]
    public void AcceptanceRejectsMissingDuplicateExcessAndInvalidReferenceEvidence()
    {
        var original = Original();
        AcceptanceCapacity[]?[] invalid = [null, [Fixed, Variable, new("Voo", "fixture", 0)],
            [Fixed, Fixed with { Name = "hartowanie" }], [Fixed with { FixedReferenceCost = 501 }],
            [Fixed with { FixedReferenceCost = -1 }], [Fixed with { FixedReferenceCost = null }],
            [Variable with { FixedReferenceCost = 400 }], [Fixed with { Source = "" }], [null!]];
        foreach (var choices in invalid)
            Assert.Equal("invalid_acceptance_capacities", SheetRules.Change(original, Advance(choices), true, [], null).Error);
        Assert.Equal("invalid_acceptance_capacities", SheetRules.Change(original with
        { RacialIdentity = original.RacialIdentity! with { Nature = null } }, Advance([Fixed]), true, [], null).Error);
        Assert.Equal("forbidden", SheetRules.Change(original, Advance([Fixed]), false, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(original, new(SheetAction.Configure, AcceptanceCapacities: [Fixed]), true, [], null).Error);
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(original with
        { RacialIdentity = original.RacialIdentity! with { Stage = HybridStage.Conflict }, AscensionUsage = new(2) }, Advance([Fixed]), true, [], null).Error);
    }

    [Fact]
    public void ReferenceCheckIsPerUseAndDoesNotAlterLearningOrLegacyEvidence()
    {
        var original = Original();
        var accepted = SheetRules.Change(original, Advance([Fixed, Variable]), true, [], null).Value!;
        Assert.True(AcceptanceCapacityRules.AllowsReference(accepted, "Hartowanie", 200));
        Assert.False(AcceptanceCapacityRules.AllowsReference(accepted, "Hartowanie", 201));
        Assert.True(AcceptanceCapacityRules.AllowsReference(accepted, "Odbicie", 500));
        Assert.False(AcceptanceCapacityRules.AllowsReference(accepted, "Odbicie", 500.01m));
        Assert.False(AcceptanceCapacityRules.AllowsReference(accepted, "Odbicie", -1));
        Assert.False(AcceptanceCapacityRules.AllowsReference(accepted, "Voo", 0));
        Assert.False(AcceptanceCapacityRules.AllowsReference(accepted with { AcceptanceCapacities = null }, "Odbicie", 400));
        Assert.Equal(original.Masteries, accepted.Masteries);
        Assert.Equal(original.Secrets, accepted.Secrets);
        Assert.Equal("hybrid_stage_transition_unavailable", SheetRules.Change(accepted, Advance([Variable]), true, [], null).Error);
        Assert.DoesNotContain("AcceptanceCapacities", JsonSerializer.Serialize(new SheetChange(SheetAction.Initialize)));
    }
}

public sealed partial class ManifestationTransactionTests
{
    [PostgresFact]
    public async Task RacialAcceptanceSelectionPersistsPrivatelyAndCannotBeReplacedBySnapshot()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        await f.Execute(CampaignAction.ChangeSheet, f.Caster, sheet: new(SheetAction.RecordRacialIdentity,
            Reason: "Fixture", RacialIdentity: new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Coexistence, "fixture")));
        await f.Execute(CampaignAction.ChangeSheet, f.Caster, sheet: new(SheetAction.RecordAscensionUsage,
            Reason: "Fixture", AscensionUsage: new(4)));
        var before = await f.Read();
        var original = Assert.Single(before.Characters);
        var choices = new AcceptanceCapacity[] { new("Odbicie", "PRIVATE_ACCEPTANCE_FIXTURE", VariableReference: true) };
        var command = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.AdvanceHybridStage, Reason: "Fixture", TargetHybridStage: HybridStage.Acceptance, AcceptanceCapacities: choices));
        var preview = await f.Service.PreviewSheet(f.Campaign, f.Master, command);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(choices, preview.Value!.Private!.AcceptanceCapacities!);
        var player = command with { ExpectedRevision = original.Revision };
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, player)).Error);
        var stream = new ProjectionStream("acceptance-reserved");
        Assert.NotNull(stream.Next(await ReadView(f, f.Player.Id)));
        var snapshot = Snapshot(before);
        await RejectOutbox(f, command, snapshot);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => f.Service.Execute(f.Campaign, f.Master, command)));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        var after = await f.Read();
        var evolved = Assert.Single(after.Characters);
        Assert.Equal(choices, evolved.Sheet!.AcceptanceCapacities!);
        Assert.Equal(6, AscensionBudgetRules.Describe(evolved.Sheet!).RemainingRounds);
        Assert.Equal(original.Revision, evolved.Revision);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        await f.AssertRecords(command.CommandId, 1);
        await ExecuteTableCommand(f, new(TableAction.Pause, "Fixture"));
        var paused = await f.Read();
        var correction = new CampaignCommand(Guid.NewGuid(), paused.Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Não remover escolhas", CheckpointRevision: before.Revision));
        Assert.Equal("acceptance_correction_barrier", (await f.Service.PreviewTable(f.Campaign, f.Master, correction)).Error);
        Assert.Equal("acceptance_correction_barrier", (await f.Service.Execute(f.Campaign, f.Master, correction)).Error);
        Assert.Equal(Snapshot(paused), Snapshot(await f.Read()));
    }
}
