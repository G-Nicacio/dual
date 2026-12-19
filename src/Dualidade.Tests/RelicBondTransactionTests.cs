using System.Diagnostics;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class RelicBondTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public Task DifferentRelicsCannotRaceIntoSameBearer() => VerifyRace(sameBearer: true);

    [PostgresFact]
    public Task DifferentBearersCannotRaceIntoSameRelic() => VerifyRace(sameBearer: false);

    private static async Task VerifyRace(bool sameBearer)
    {
        var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!)
        {
            ApplicationName = $"relic-race-{Guid.NewGuid():N}"
        };
        await using var db = NpgsqlDataSource.Create(settings.ConnectionString);
        await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision(
            $"relic-race-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de concorrência de vínculo", default);
        async Task<CampaignState> Read()
        {
            await using var tx = await new CampaignStore(db).Begin(campaign, default);
            return tx.State;
        }
        async Task<CampaignAck> Execute(CampaignAction action, AssetChange? change = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", AssetChange: change is null ? null : change with { Reason = "Fixture" }));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { "one", "two" })
        {
            await Execute(CampaignAction.Assets, new(AssetAction.SaveSoul, Soul: new("soul-" + id, id)));
            await Execute(CampaignAction.Assets, new(AssetAction.SaveTechnique, Technique: new("tech-" + id, id, "Fixture", "", "")));
            await Execute(CampaignAction.Assets, new(AssetAction.AssignTechnique, TechniqueId: "tech-" + id, SoulId: "soul-" + id));
            await Execute(CampaignAction.Assets, new(AssetAction.SaveRelic, Relic: new(id, id, "soul-" + id, "", "", "", "Forma", 100, 100)));
        }
        var initial = await Read();
        Assert.Empty(initial.Assets!.Bonds ?? []);
        CampaignCommand Bind(string id, string relic, Guid bearer) => new(Guid.NewGuid(), initial.Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.BindRelic, Id: id, RelicId: relic, CharacterId: bearer, Consent: true, Reason: "Fixture"));
        var inputs = new[] { Bind("first", "one", a), Bind("second", sameBearer ? "two" : "one", sameBearer ? a : b) };
        // Both clients can preview the same free snapshot, but only one may commit.
        foreach (var input in inputs)
        {
            var preview = await service.PreviewAssets(campaign, gm, input);
            Assert.True(preview.IsSuccess, preview.Error);
        }
        Assert.Equal(JsonSerializer.Serialize(initial), JsonSerializer.Serialize(await Read()));
        var otherService = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        Task<Result<CampaignAck>> first;
        Task<Result<CampaignAck>> second;
        var bothWaiting = false;
        // Hold the actual campaign row until both independent connections are observed waiting in PostgreSQL.
        // This is not just Task.WhenAll over a pair that might run sequentially.
        await using (var gate = await store.Begin(campaign, timeout.Token))
        {
            first = service.Execute(campaign, gm, inputs[0], timeout.Token);
            second = otherService.Execute(campaign, gm, inputs[1], timeout.Token);
            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < TimeSpan.FromSeconds(10) && !first.IsCompleted && !second.IsCompleted)
            {
                await using var observe = db.CreateCommand("""
                    SELECT count(*) FROM pg_stat_activity
                    WHERE application_name=$1 AND datname=current_database()
                    AND wait_event_type='Lock' AND query LIKE '%FROM app_campaigns%FOR UPDATE%'
                    AND cardinality(pg_blocking_pids(pid)) > 0
                    """);
                observe.Parameters.AddWithValue(settings.ApplicationName);
                if ((long)(await observe.ExecuteScalarAsync(timeout.Token))! == 2L)
                {
                    bothWaiting = true;
                    break;
                }
                await Task.Delay(50, timeout.Token);
            }
        }
        var results = await Task.WhenAll(first, second);
        Assert.True(bothWaiting, "As duas confirmações devem disputar a linha real da campanha no PostgreSQL.");
        Assert.Single(results, r => r.IsSuccess);
        var winner = results[0].IsSuccess ? 0 : 1;
        var loser = 1 - winner;
        Assert.Equal("stale_revision", results[loser].Error);
        var saved = await Read();
        Assert.Equal(initial.Revision + 1, saved.Revision);
        var bond = Assert.Single(saved.Assets!.Bonds!);
        Assert.Equal(inputs[winner].AssetChange!.Id, bond.Id);
        Assert.Equal(inputs[winner].AssetChange!.RelicId, bond.RelicId);
        Assert.Equal(inputs[winner].AssetChange!.CharacterId!.Value, bond.BearerId);
        Assert.Null(bond.End);
        Assert.Single(saved.Assets.History!, h => h.Action == "BindRelic");
        var stable = JsonSerializer.Serialize(saved);
        // Refreshing revision must not bypass the actual exclusivity invariant.
        var retry = inputs[loser] with { ExpectedRevision = saved.Revision };
        Assert.Equal("relic_bond_conflict", (await otherService.PreviewAssets(campaign, gm, retry)).Error);
        Assert.Equal("relic_bond_conflict", (await otherService.Execute(campaign, gm, retry)).Error);
        var replay = await otherService.Execute(campaign, gm, inputs[winner]);
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(results[winner].Value, replay.Value);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        await using (var tx = await store.Begin(campaign, default))
        {
            Assert.NotNull(await tx.FindReceipt(gm.Id, inputs[winner].CommandId, default));
            Assert.Null(await tx.FindReceipt(gm.Id, inputs[loser].CommandId, default));
        }
        await using var events = db.CreateCommand("""
            SELECT count(*), count(o.event_id)
            FROM campaign_events e LEFT JOIN campaign_outbox o ON o.event_id=e.event_id
            WHERE e.campaign_id=$1 AND e.command_id=ANY($2)
            """);
        events.Parameters.AddWithValue(campaign);
        events.Parameters.AddWithValue(inputs.Select(i => i.CommandId).ToArray());
        await using var rows = await events.ExecuteReaderAsync();
        Assert.True(await rows.ReadAsync());
        Assert.Equal(1L, rows.GetInt64(0));
        Assert.Equal(1L, rows.GetInt64(1));
    }
}
