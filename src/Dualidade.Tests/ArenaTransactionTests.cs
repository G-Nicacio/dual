using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class ArenaTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string c) => c; public string Unprotect(string c) => c; }
    [PostgresFact]
    public async Task N010_TwoControllersAgreePreviewIsPureAndExecutionIsTransactionalIdempotentAndRevocable()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User() => await accounts.Provision($"arena-{Guid.NewGuid():N}@dualidade.test", "Fixture arena", "fixture_password_only_42!");
        var gm = await User(); var p1 = await User(); var p2 = await User(); var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Arena sintética", default);
        var fixture = ArenaExecutionTests.SetupArena() with
        {
            Id = campaign,
            Members = [new(gm.Id, CampaignRole.GameMaster), new(p1.Id, CampaignRole.Player), new(p2.Id, CampaignRole.Player)],
            Access = [new(CombatEngineTests.A, p1.Id, true), new(CombatEngineTests.A, p2.Id, true)]
        };
        var policy = new EnergyPolicy("cost", "Uso conhecido", "test-1", EnergyCategory.Conventional, 10, true, SurchargeApplies: false, Source: "fixture");
        fixture = fixture with
        {
            Characters = fixture.Characters.Select(c => c.Id == CombatEngineTests.A ? c with { Sheet = c.Sheet! with { Resources = c.Sheet.Resources! with { Policies = [policy] } } } : c).ToList(),
            Encounters = [fixture.Encounters!.Single() with { Participants = fixture.Encounters!.Single().Participants.Select(p => p.Profile.CharacterId == CombatEngineTests.A ? p with { Profile = p.Profile with { Attacks = [CombatEngineTests.Attack() with { EnergyPolicyIds = ["cost"] }] } } : p).ToArray() }]
        };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2")) { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(campaign); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var actor = CombatEngineTests.A;
        var command = new CampaignCommand(Guid.NewGuid(), ArenaProjection.Revision(fixture, p1.Id), CampaignAction.Arena, TargetId: actor,
            ArenaChange: new(ArenaAction.Move, ActorId: actor, Destination: new(7, 5)));
        var frozen = JsonSerializer.Serialize(await Read());
        var first = await service.PreviewArena(campaign, p1, command); var second = await service.PreviewArena(campaign, p2, command);
        Assert.True(first.IsSuccess, first.Error); Assert.True(second.IsSuccess, second.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Value!.Plan), JsonSerializer.Serialize(second.Value!.Plan)); Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var approved = command with { ArenaChange = command.ArenaChange! with { PlanFingerprint = first.Value.Plan!.Fingerprint } };
        Assert.Equal("spatial_plan_changed", (await service.Execute(campaign, p1, approved with { ArenaChange = approved.ArenaChange! with { PlanFingerprint = "forjado" } })).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, p1, approved with { ArenaChange = new(ArenaAction.UpsertEntity) })).Error);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_arena_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, p1, approved)); Assert.Equal(frozen, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_arena_reject"); await remove.ExecuteNonQueryAsync(); }
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, p1, approved))); Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        var after = await Read(); Assert.Equal(1, after.Revision); Assert.Equal(6, after.Encounters!.Single().Turn!.MovementSpent);
        Assert.Equal(new Position3(7, 5), after.Encounters!.Single().Participants.Single(p => p.Profile.CharacterId == actor).Profile.Position);
        var revoked = await service.Execute(campaign, gm, new(Guid.NewGuid(), after.Revision, CampaignAction.RevokeCharacter, TargetId: actor, UserId: p1.Id)); Assert.True(revoked.IsSuccess, revoked.Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, p1, approved)).Error);
        var current = await Read(); var attack = new CampaignCommand(Guid.NewGuid(), ArenaProjection.Revision(current, p2.Id), CampaignAction.Arena, TargetId: actor,
            ArenaChange: new(ArenaAction.MoveAndAttack, ActorId: actor, TargetId: CombatEngineTests.B, AttackId: "hit"));
        var costPreview = await service.PreviewArena(campaign, p2, attack); Assert.True(costPreview.IsSuccess, costPreview.Error); Assert.Equal(10, costPreview.Value!.EnergyCost);
        var config = await service.Execute(campaign, gm, new(Guid.NewGuid(), current.Revision, CampaignAction.Resources, TargetId: actor,
            ResourceChange: new(ResourceAction.Configure, Configuration: new(ControlOverride: .5m, Policies: [policy]), Reason: "Mudança sintética de custo")));
        Assert.True(config.IsSuccess, config.Error);
        Assert.Equal("stale_revision", (await service.Execute(campaign, p2, attack with { ArenaChange = attack.ArenaChange! with { PlanFingerprint = costPreview.Value.Plan!.Fingerprint } })).Error);
        var damage = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Resources, TargetId: actor,
            ResourceChange: new(ResourceAction.Health, Health: new(HealthAction.Damage, 70, Origin: "Fixture 0 HP"), Reason: "Fixture 0 HP")));
        Assert.True(damage.IsSuccess, damage.Error);
        var reach = await service.ReachableArena(campaign, p2, actor, NavigationMode.Walk); Assert.True(reach.IsSuccess, reach.Error); Assert.Single(reach.Value!);
        await using var audit = db.CreateCommand("SELECT rule_version FROM campaign_events WHERE campaign_id=$1 AND command_id=$2"); audit.Parameters.AddWithValue(campaign); audit.Parameters.AddWithValue(approved.CommandId);
        Assert.Equal(ArenaRules.Version, await audit.ExecuteScalarAsync());
    }
}
