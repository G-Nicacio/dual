using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ReviewedEnergyFlowFoundationTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class ReviewedEnergyFlowTransactionTests
{
    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    private sealed record Shot(decimal? Hp, decimal? Energy, decimal? TargetHp, long Cursor, string[] Events);

    [PostgresFact]
    public async Task ConventionalPendingAttackRechecksPersistedRevocationWithoutPartialCommit()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var control = await Run(db, strahl: false, revoke: false);
        Assert.Equal(2750, control.Energy);
        var revoked = await Run(db, strahl: false, revoke: true);
        Assert.Equal(4000, revoked.Energy);
        Assert.DoesNotContain("attack", revoked.Events);
        Assert.Contains("attack", control.Events);
    }

    [PostgresFact]
    public async Task StrahlIgnoresRevokedConventionalLimitAndSettlesVitalOnceAfterReconnect()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var control = await Run(db, strahl: true, revoke: false);
        var revoked = await Run(db, strahl: true, revoke: true);
        Assert.Equal(50, control.Hp);
        Assert.Equal(0, control.Energy);
        Assert.Equal(control.Hp, revoked.Hp);
        Assert.Equal(control.Energy, revoked.Energy);
        Assert.Equal(control.TargetHp, revoked.TargetHp);
        Assert.Equal(control.Cursor, revoked.Cursor);
        Assert.Equal(control.Events, revoked.Events);
        Assert.Equal(new[] { "strahl_energy_committed", "attack", "strahl_vital_settled" },
            revoked.Events.Where(e => e == "attack" || e.StartsWith("strahl_", StringComparison.Ordinal)));
    }

    private static async Task<Shot> Run(NpgsqlDataSource db, bool strahl, bool revoke)
    {
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"energy-flow-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "Energia experimental descartavel", default);
        async Task<CampaignState> Read()
        {
            await using var tx = await store.Begin(id, default);
            return tx.State;
        }
        var initial = await Read();
        var state = strahl ? StrahlCombatTests.Ready() : Setup();
        state = strahl ? AttachRacialFlow(state, Character(state, A)) : CombatFlow(state);
        state = state with { Id = id, Members = initial.Members, Audit = initial.Audit, Revision = initial.Revision };
        // Test-only injection: the public import/authorization gates remain closed.
        async Task PersistFixture(CampaignState snapshot)
        {
            await using var connection = await db.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var command = new NpgsqlCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2", connection, transaction);
            command.Parameters.AddWithValue(JsonSerializer.Serialize(snapshot));
            command.Parameters.AddWithValue(id);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
            await transaction.CommitAsync();
        }
        await PersistFixture(state);
        var attack = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Combat, TargetId: A,
            CombatChange: new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: strahl ? "strahl" : "hit", Reason: "Fixture"));
        var declaration = await service.Execute(id, gm, attack);
        Assert.True(declaration.IsSuccess, declaration.Error);
        var pending = await Read();
        Assert.NotNull(Encounter(pending).Pending);
        Assert.Equal(4000, Character(pending, A).CurrentEnergy);
        var limit = EnergyRules.Derive(pending, Character(pending, A)).Value!.Limit;
        if (revoke)
        {
            // Persist authority loss without a revision bump, deliberately isolating the payment
            // revalidation from the stale-revision guard. This is not a public revoke command.
            await PersistFixture(RevokeFlow(pending, "EN06"));
        }
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var current = await Read();
        var currentLimit = EnergyRules.Derive(current, Character(current, A)).Value!.Limit;
        if (revoke) Assert.True(currentLimit < limit);
        else Assert.Equal(limit, currentLimit);
        var response = new CampaignCommand(Guid.NewGuid(), current.Revision, CampaignAction.Combat, TargetId: B,
            CombatChange: new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15)], Reason: "Fixture"));
        var snapshot = JsonSerializer.Serialize(current);
        async Task<long> Count(string sql)
        {
            await using var command = db.CreateCommand(sql);
            command.Parameters.AddWithValue(id);
            command.Parameters.AddWithValue(response.CommandId);
            return (long)(await command.ExecuteScalarAsync())!;
        }
        const string receipts = "SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2";
        const string events = "SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2";
        if (!strahl && revoke)
        {
            var rejected = await service.Execute(id, gm, response);
            Assert.Equal("energy_limit_exceeded", rejected.Error);
            Assert.Equal(snapshot, JsonSerializer.Serialize(await Read()));
            Assert.Equal(0L, await Count(receipts));
            Assert.Equal(0L, await Count(events));
        }
        else
        {
            var replay = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(id, gm, response)));
            Assert.All(replay, r => Assert.True(r.IsSuccess, r.Error));
            var done = await Read();
            Assert.Equal(current.Revision + 1, done.Revision);
            Assert.Null(Encounter(done).Pending);
            Assert.Equal(current.Audit.Count + 1, done.Audit.Count);
            Assert.Equal(1L, await Count(receipts));
            Assert.Equal(1L, await Count(events));
            Assert.Single(Encounter(done).Events!, e => e.Kind == "attack");
        }
        var final = await Read();
        return new(Character(final, A).CurrentHp, Character(final, A).CurrentEnergy, Character(final, B).CurrentHp,
            Encounter(final).RandomCursor, Encounter(final).Events!.Select(e => e.Kind).ToArray());
    }
}
