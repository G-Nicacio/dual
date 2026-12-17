using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed partial class ManifestationTransactionTests
{
    private static async Task<CampaignView> ReadView(Fixture f, Guid actor)
    {
        var view = await f.Store.WithProjection(f.Campaign, actor, v => Task.FromResult(v), default);
        Assert.NotNull(view);
        return view;
    }

    private static async Task<CampaignCommand> PrepareTableCommand(Fixture f, TableChange change)
    {
        var state = await f.Read();
        var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Table, TableChange: change);
        var preview = await f.Service.PreviewTable(f.Campaign, f.Master, command);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(Snapshot(state), Snapshot(await f.Read()));
        return command with { TableChange = change with { Approval = preview.Value!.Approval } };
    }

    private static async Task<CampaignCommand> ExecuteTableCommand(Fixture f, TableChange change)
    {
        var command = await PrepareTableCommand(f, change);
        var applied = await f.Service.Execute(f.Campaign, f.Master, command);
        Assert.True(applied.IsSuccess, applied.Error);
        return command;
    }

    private static void AssertReservedProjection(CampaignView view, string instanceId)
    {
        Assert.Null(view.Assets!.Private);
        Assert.Null(view.Timeline!.Private);
        Assert.Null(view.Table!.Corrections);
        Assert.DoesNotContain(view.Assets.Instances, i => i.Id == instanceId);
        // Mesma serialização web usada para exportar a visão autorizada e transmitir ao hub.
        var json = JsonSerializer.Serialize(view, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("RESERVED_L01_FIXTURE", json);
        Assert.DoesNotContain(instanceId, json);
        Assert.DoesNotContain("activationTrace", json);
        Assert.DoesNotContain("immediateTargets", json);
    }

    [PostgresFact]
    public async Task CorrectionRestoresComposedManifestationAndPreservesReceiptWithoutReapplying()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db, [new(0, EffectOperation.Damage, "always", "Fixture", 3), new(1, EffectOperation.Energy, "always", "Fixture", -5)]);
        var initial = await f.Read();
        const string id = "reserved-composed-correction";
        var change = f.Activation(id) with
        {
            Action = AssetAction.ResolveManifestationImmediate,
            ImmediateTargets = [new(0, f.Caster), new(1, f.Caster)]
        };
        var activation = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, TargetId: f.Caster, AssetChange: change);
        var stream = new ProjectionStream("before-correction");
        Assert.True(stream.Next(await ReadView(f, f.Player.Id))!.Reset);
        var used = await f.Service.Execute(f.Campaign, f.Master, activation);
        Assert.True(used.IsSuccess, used.Error);
        var active = await f.Read();
        Assert.Equal(75m, Balance(active));
        Assert.Equal(20m, active.Characters.Single().Sheet!.CurrentHp);
        var gm = await ReadView(f, f.Master.Id);
        Assert.Equal(activation.CommandId, Assert.Single(gm.Assets!.Private!.Instances!).ActivationTrace!.CommandId);
        var packet = stream.Next(await ReadView(f, f.Player.Id));
        Assert.NotNull(packet);
        Assert.False(packet.Reset);
        AssertReservedProjection(packet.Snapshot, id);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        await ExecuteTableCommand(f, new(TableAction.Pause, "Pausa de fixture"));
        var correction = await PrepareTableCommand(f, new(TableAction.Correct, "Correção de fixture", CheckpointRevision: initial.Revision));
        var preview = await f.Service.PreviewTable(f.Campaign, f.Master, correction);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Contains(preview.Value!.Changes, c => c.Contains("Manifestação " + id, StringComparison.Ordinal));
        Assert.Equal("forbidden", (await f.Service.PreviewTable(f.Campaign, f.Player, correction)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, correction)).Error);
        var before = Snapshot(await f.Read());
        await RejectOutbox(f, correction, before);
        var corrected = await f.Service.Execute(f.Campaign, f.Master, correction);
        Assert.True(corrected.IsSuccess, corrected.Error);
        var restored = await f.Read();
        Assert.Equal(100m, Balance(restored));
        Assert.Equal(23m, restored.Characters.Single().Sheet!.CurrentHp);
        Assert.Empty(restored.Assets!.Instances ?? []);
        Assert.Equal(JsonSerializer.Serialize(initial.Assets), JsonSerializer.Serialize(restored.Assets));
        Assert.Contains(activation.CommandId, Assert.Single(restored.Table!.Corrections!).InvalidatedCommands);
        Assert.True(restored.Characters.Single().Revision > active.Characters.Single().Revision);
        await f.AssertRecords(activation.CommandId, 1);
        await f.AssertRecords(correction.CommandId, 1);
        var stable = Snapshot(restored);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, activation)).IsSuccess);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, correction)).IsSuccess);
        Assert.Equal(stable, Snapshot(await f.Read()));
        var reset = new ProjectionStream("after-correction").Next(await ReadView(f, f.Player.Id))!;
        Assert.True(reset.Reset);
        Assert.Equal(0L, reset.Sequence);
        AssertReservedProjection(reset.Snapshot, id);
        await ExecuteTableCommand(f, new(TableAction.SetController, "Revogar controle de fixture", CharacterId: f.Caster, UserId: f.Player.Id, Control: false));
        var revoked = await ReadView(f, f.Player.Id);
        Assert.DoesNotContain(revoked.Characters, c => c.Id == f.Caster && (c.CanControl || c.Sheet is not null));
        AssertReservedProjection(revoked, id);
    }

    [PostgresFact]
    public async Task PendingMaintenanceSurvivesFreshProjectionAndSafeCorrectionRestoresPinnedSchedule()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        await f.Execute(CampaignAction.Resources, f.Caster, resource: new(ResourceAction.SetBalance, Balance: 25, Reason: "Fixture"));
        var initial = await f.Read();
        const string id = "reserved-scheduled-correction";
        var prepared = ManifestationScheduleRules.Prepare(initial, initial.Revision, Guid.NewGuid(), f.Activation(id), 5, 5);
        Assert.True(prepared.IsSuccess, prepared.Error);
        // Apenas fixture descartável: ainda não há comando de produção de ativação com agenda.
        await using (var seed = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        {
            seed.Parameters.AddWithValue(Snapshot(prepared.Value!));
            seed.Parameters.AddWithValue(f.Campaign);
            Assert.Equal(1, await seed.ExecuteNonQueryAsync());
        }
        var scheduled = await f.Read();
        Assert.Equal(5m, Balance(scheduled));
        var advance = new CampaignCommand(Guid.NewGuid(), scheduled.Revision, CampaignAction.Resources,
            ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 15, Reason: "Fixture"));
        var advanced = await f.Service.Execute(f.Campaign, f.Master, advance);
        Assert.True(advanced.IsSuccess, advanced.Error);
        var pending = await f.Read();
        Assert.Equal(5m, pending.Timeline!.Seconds);
        Assert.Equal(5m, Balance(pending));
        Assert.Equal("insufficient_energy", pending.Timeline.Decision!.Reason);
        Assert.Equal(InstanceStatus.Active, Instance(pending).Status);
        var gmReset = new ProjectionStream("gm-reconnect").Next(await ReadView(f, f.Master.Id))!;
        Assert.True(gmReset.Reset);
        Assert.Equal(pending.Timeline.Decision, gmReset.Snapshot.Timeline!.Private!.Decision);
        AssertReservedProjection(new ProjectionStream("player-reconnect").Next(await ReadView(f, f.Player.Id))!.Snapshot, id);
        Assert.Equal(Snapshot(pending), Snapshot(await f.Read()));
        await ExecuteTableCommand(f, new(TableAction.Pause, "Pausa de fixture"));
        var unsafeCorrection = new CampaignCommand(Guid.NewGuid(), (await f.Read()).Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Ainda existe decisão", CheckpointRevision: scheduled.Revision));
        Assert.Equal("pause_at_safe_boundary", (await f.Service.PreviewTable(f.Campaign, f.Master, unsafeCorrection)).Error);
        await f.Execute(CampaignAction.Assets, asset: new(AssetAction.EndManifestation, Id: id, Reason: "Fim de fixture"));
        var ended = await f.Read();
        Assert.Null(ended.Timeline!.Decision);
        Assert.Empty(ended.Timeline.Effects!);
        Assert.Equal(InstanceStatus.Ended, Instance(ended).Status);
        var correction = await PrepareTableCommand(f, new(TableAction.Correct, "Restaurar agenda de fixture", CheckpointRevision: scheduled.Revision));
        var preview = await f.Service.PreviewTable(f.Campaign, f.Master, correction);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Contains(preview.Value!.Changes, c => c.Contains("Agenda manifestation:" + id, StringComparison.Ordinal));
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, correction)).IsSuccess);
        var restored = await f.Read();
        Assert.Equal(5m, Balance(restored));
        Assert.Equal(JsonSerializer.Serialize(scheduled.Assets), JsonSerializer.Serialize(restored.Assets));
        Assert.Equal(JsonSerializer.Serialize(scheduled.Timeline), JsonSerializer.Serialize(restored.Timeline));
        Assert.Contains(advance.CommandId, Assert.Single(restored.Table!.Corrections!).InvalidatedCommands);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, advance)).IsSuccess);
        Assert.Equal(Snapshot(restored), Snapshot(await f.Read()));
        await ExecuteTableCommand(f, new(TableAction.Resume, "Retomar fixture"));
        var retry = advance with { CommandId = Guid.NewGuid(), ExpectedRevision = (await f.Read()).Revision };
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, retry)).IsSuccess);
        var again = await f.Read();
        Assert.Equal(pending.Timeline.Decision, again.Timeline!.Decision);
        Assert.Equal(5m, Balance(again));
        Assert.Equal(InstanceStatus.Active, Instance(again).Status);
        await f.AssertRecords(advance.CommandId, 1);
        await f.AssertRecords(retry.CommandId, 1);
    }
}
