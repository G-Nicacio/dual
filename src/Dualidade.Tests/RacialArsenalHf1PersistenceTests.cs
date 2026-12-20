using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalPersistenceTests
{
    [PostgresFact]
    public async Task Hf1PriorityPersistsAcrossRealConcurrentTransactionsRollbackReconnectAndRevocation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User(string name) => await accounts.Provision($"hf1-{name}-{Guid.NewGuid():N}@dualidade.test", name, "fixture_only_42!");
        var gm = await User("gm"); var first = await User("first"); var primary = await User("primary"); var last = await User("last");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System); var id = await store.Create(gm.Id, Guid.NewGuid(), "HF1 sintética", default);
        var fixture = RacialArsenalTests.PriorityFixture() with
        {
            Id = id,
            Members = [new(gm.Id, CampaignRole.GameMaster), new(first.Id, CampaignRole.Player), new(primary.Id, CampaignRole.Player), new(last.Id, CampaignRole.Player)],
            Access = [new(RacialArsenalTests.PriorityFirst, first.Id, true), new(B, primary.Id, true), new(RacialArsenalTests.PriorityLast, last.Id, true)]
        };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2")) { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(id); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        CampaignCommand Response(CampaignState s, UserIdentity user, Guid actor) => new(Guid.NewGuid(), CombatProjection.Revision(s, user.Id, null), CampaignAction.Combat, TargetId: actor, CombatChange: new(CombatAction.React, ActorId: actor));
        var state = await Read(); var stable = JsonSerializer.Serialize(state); var wrong = await service.Execute(id, last, Response(state, last, RacialArsenalTests.PriorityLast)); Assert.False(wrong.IsSuccess); Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var projection = JsonSerializer.Serialize(CombatProjection.Project(state, primary.Id)); Assert.DoesNotContain(RacialArsenalTests.PriorityLast.ToString(), projection); Assert.DoesNotContain("PrimaryResponse", projection); Assert.DoesNotContain("primaryResponse", projection);
        var command = Response(state, first, RacialArsenalTests.PriorityFirst);
        await using (var constraint = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT hf1_priority_reject CHECK(false) NOT VALID")) await constraint.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(id, first, command)); Assert.Equal(stable, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT hf1_priority_reject"); await remove.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(id, first, command))), r => Assert.True(r.IsSuccess, r.Error));
        state = await Read(); Assert.Equal(B, Encounter(state).Pending!.ReactorId); Assert.Equal(1, Encounter(state).Pending!.Priority!.Index);
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System); Assert.True((await service.Execute(id, first, command)).IsSuccess);
        Assert.True((await service.Execute(id, primary, Response(await Read(), primary, B))).IsSuccess);
        state = await Read(); Assert.Equal(RacialArsenalTests.PriorityLast, Encounter(state).Pending!.ReactorId);
        Assert.True((await service.Execute(id, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RevokeCharacter, TargetId: RacialArsenalTests.PriorityLast, UserId: last.Id))).IsSuccess);
        Assert.Equal("not_found", (await service.Execute(id, last, Response(await Read(), last, RacialArsenalTests.PriorityLast))).Error);
        state = await Read(); var finish = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Combat, TargetId: RacialArsenalTests.PriorityLast, CombatChange: new(CombatAction.React, ActorId: RacialArsenalTests.PriorityLast, PhysicalRolls: [new(20, 10)], Reason: "Mestre responde pelo participante sem controlador"));
        Assert.True((await service.Execute(id, gm, finish)).IsSuccess); state = await Read(); Assert.Null(Encounter(state).Pending);
        Assert.All(new[] { RacialArsenalTests.PriorityFirst, RacialArsenalTests.PriorityLast }, actor => Assert.Equal(9000, Character(state, actor).CurrentEnergy));
    }
}
