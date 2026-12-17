using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed partial class ManifestationTransactionTests
{
    [Fact]
    public void ScheduleRequestIsOptionalForLegacyCommandSerialization()
    {
        var legacy = new AssetChange(AssetAction.RecordManifestation, Id: "legacy", Reason: "Fixture");
        var json = JsonSerializer.Serialize(legacy);
        Assert.DoesNotContain("ScheduleRequest", json);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<AssetChange>(json)));
        var scheduled = legacy with { Action = AssetAction.RecordScheduledManifestation, ScheduleRequest = new(5, 5) };
        Assert.Equal(scheduled, JsonSerializer.Deserialize<AssetChange>(JsonSerializer.Serialize(scheduled)));
        Assert.NotEqual(json, JsonSerializer.Serialize(scheduled));
    }

    [PostgresFact]
    public async Task ExplicitScheduleActivationPreviewRollbackReplayAndExpiryUseRealService()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var initial = await f.Read();
        var before = Snapshot(initial);
        var change = f.Activation("reserved-schedule-command") with
        {
            Action = AssetAction.RecordScheduledManifestation,
            ScheduleRequest = new(5, 5)
        };
        var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, TargetId: f.Caster, AssetChange: change);
        var paused = initial with { Table = new(Paused: true) };
        Assert.Equal("manifestation_schedule_unavailable", AssetEngine.Apply(paused, input.CommandId, change).Error);
        Assert.Equal(before, Snapshot(initial));
        var preview = await f.Service.PreviewAssets(f.Campaign, f.Master, input);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(80m, preview.Value!.Characters.Single().Sheet!.CurrentEnergy);
        Assert.Equal(20m, Assert.Single(preview.Value.Assets!.Private!.Instances!).Schedule!.ExpiresAt);
        Assert.Equal(before, Snapshot(await f.Read()));
        Assert.Equal("forbidden", (await f.Service.PreviewAssets(f.Campaign, f.Player, input)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, input)).Error);
        Assert.Equal("invalid_asset_command", (await f.Service.Execute(f.Campaign, f.Master, input with { TargetId = Guid.NewGuid() })).Error);
        foreach (var invalid in new[]
        {
            change with { ScheduleRequest = null },
            change with { ScheduleRequest = new(20, 5) },
            change with { ScheduleRequest = new(5, 0) },
            change with { Amount = 999 },
            change with { ImmediateTargets = [new(0, f.Caster)] }
        })
        {
            var rejected = input with { AssetChange = invalid };
            Assert.Equal("invalid_manifestation_schedule", (await f.Service.PreviewAssets(f.Campaign, f.Master, rejected)).Error);
            Assert.Equal("invalid_manifestation_schedule", (await f.Service.Execute(f.Campaign, f.Master, rejected)).Error);
            Assert.Equal(before, Snapshot(await f.Read()));
            await f.AssertRecords(input.CommandId, 0);
        }
        Assert.Equal("invalid_asset_command", (await f.Service.Execute(f.Campaign, f.Master,
            input with { AssetChange = change with { Action = AssetAction.RecordManifestation } })).Error);
        await RejectOutbox(f, input, before);
        var repeated = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, input)));
        Assert.All(repeated, r => Assert.True(r.IsSuccess, r.Error));
        var active = await f.Read();
        Assert.Equal(initial.Revision + 1, active.Revision);
        Assert.Equal(80m, Balance(active));
        Assert.Equal(input.CommandId, Instance(active).ActivationTrace!.CommandId);
        Assert.Equal(20m, Instance(active).Schedule!.ExpiresAt);
        Assert.Equal(5m, Assert.Single(active.Timeline!.Effects!).NextMaintenanceAt);
        await f.AssertRecords(input.CommandId, 1);
        Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Campaign, f.Master,
            input with { AssetChange = change with { ScheduleRequest = new(6, 5) } })).Error);
        Assert.Equal(Snapshot(active), Snapshot(await f.Read()));
        AssertReservedProjection(await ReadView(f, f.Player.Id), change.Id!);
        var advance = new CampaignCommand(Guid.NewGuid(), active.Revision, CampaignAction.Resources,
            ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 20, Reason: "Fixture"));
        var expired = await f.Service.Execute(f.Campaign, f.Master, advance);
        Assert.True(expired.IsSuccess, expired.Error);
        var after = await f.Read();
        Assert.Equal(50m, Balance(after));
        Assert.Equal(20m, after.Timeline!.Seconds);
        Assert.Empty(after.Timeline.Effects!);
        Assert.Equal(InstanceStatus.Ended, Instance(after).Status);
        Assert.Equal(20m, Instance(after).End);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, input)).IsSuccess);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, advance)).IsSuccess);
        Assert.Equal(Snapshot(after), Snapshot(await f.Read()));
        await f.AssertRecords(advance.CommandId, 1);
    }
}
