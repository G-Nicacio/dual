using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class ResourceTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task E010_RestPreviewConcurrentReplayRollbackAndEventClock()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var user = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"resources-{Guid.NewGuid():N}@dualidade.test", "Recursos sintéticos", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(user.Id, Guid.NewGuid(), "Fixture temporal", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null)
        {
            var result = await service.Execute(campaign, user, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", TargetId: target, SheetChange: sheet, ResourceChange: resource));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var id = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 10000), Reason: "Fixture"));
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 23, CurrentEnergy: 0, Reason: "Fixture"));
        await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Reason: "Fixture"));
        var rest = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Resources,
            ResourceChange: new(ResourceAction.Rest, Rest: new(28800, [new(id, [new(0, 28800, ActivityKind.Sleep)], Eligibility: RestEligibility.None)]), Reason: "Fixture"));
        var before = JsonSerializer.Serialize(await Read());
        var preview = await service.PreviewResources(campaign, user, rest); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        Assert.Equal(28800, preview.Value!.Timeline!.Seconds);
        var replay = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, user, rest)));
        Assert.All(replay, r => Assert.True(r.IsSuccess, r.Error));
        var state = await Read(); Assert.Equal(rest.ExpectedRevision + 1, state.Revision); Assert.Equal(28800, state.Timeline!.Seconds);
        Assert.Single(state.Timeline.Rests!); Assert.Equal(1000, state.Characters.Single().Sheet!.CurrentEnergy); Assert.Equal(23, state.Characters.Single().Sheet!.CurrentHp);
        var frozen = JsonSerializer.Serialize(state);
        Assert.Equal("stale_revision", (await service.Execute(campaign, user, rest with { CommandId = Guid.NewGuid() })).Error);
        Assert.Equal("idempotency_conflict", (await service.Execute(campaign, user, rest with { ResourceChange = new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture") })).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_resource_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, user,
                new(Guid.NewGuid(), state.Revision, CampaignAction.Resources, ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Falha injetada"))));
            Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_resource_reject"); await remove.ExecuteNonQueryAsync(); }
        await using var audit = db.CreateCommand("SELECT rule_version,game_time_seconds FROM campaign_events WHERE campaign_id=$1 AND command_id=$2");
        audit.Parameters.AddWithValue(campaign); audit.Parameters.AddWithValue(rest.CommandId);
        await using var reader = await audit.ExecuteReaderAsync(); Assert.True(await reader.ReadAsync()); Assert.Equal("resources-3-control", reader.GetString(0)); Assert.Equal(28800, reader.GetDecimal(1));
        Assert.False(await reader.ReadAsync());
    }
}
