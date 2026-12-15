using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class TableTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string c) => c; public string Unprotect(string c) => c; }
    [PostgresFact]
    public async Task M006_CorrectionPreviewDependenciesConcurrencyReplayAndPermissionBarrierAreTransactional()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User() => await accounts.Provision($"table-{Guid.NewGuid():N}@dualidade.test", "Participante sintético", "fixture_password_only_42!");
        var gm = await User(); var player = await User(); var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "Fixture mesa", default);
        var fixture = ArenaExecutionTests.SetupArena() with { Id = id, Members = [new(gm.Id, CampaignRole.GameMaster, "Mestre"), new(player.Id, CampaignRole.Player, "Jogador")], Access = [new(A, player.Id, true)] };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2")) { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(id); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        async Task<CampaignCommand> Arena(ArenaChange change)
        {
            var s = await Read(); var c = new CampaignCommand(Guid.NewGuid(), ArenaProjection.Revision(s, player.Id), CampaignAction.Arena, TargetId: A, ArenaChange: change);
            var p = await service.PreviewArena(id, player, c); Assert.True(p.IsSuccess, p.Error);
            return c with { ArenaChange = change with { PlanFingerprint = p.Value!.Plan!.Fingerprint } };
        }
        async Task<CampaignCommand> Table(TableChange change)
        {
            var c = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: change);
            var before = JsonSerializer.Serialize(await Read()); var p = await service.PreviewTable(id, gm, c); Assert.True(p.IsSuccess, p.Error); Assert.Equal(before, JsonSerializer.Serialize(await Read()));
            return c with { TableChange = change with { Approval = p.Value!.Approval } };
        }
        var move = await Arena(new(ArenaAction.Move, ActorId: A, Destination: new(2, 5))); Assert.True((await service.Execute(id, player, move)).IsSuccess);
        var attack = await Arena(new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit")); Assert.True((await service.Execute(id, player, attack)).IsSuccess);
        var pause = await Table(new(TableAction.Pause, "Pausa de fixture")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        Assert.True((await service.Execute(id, player, move)).IsSuccess); // Recibo de ação já aplicada não repete gasto durante pausa.
        Assert.Equal("pause_at_safe_boundary", (await service.PreviewTable(id, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: new(TableAction.Correct, "Fixture", CheckpointRevision: 0)))).Error);
        var resume = await Table(new(TableAction.Resume, "Retomada de fixture")); Assert.True((await service.Execute(id, gm, resume)).IsSuccess);
        var react = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Combat, CombatChange: new(CombatAction.React, ActorId: B, Reason: "Dado físico autorizado", PhysicalRolls: [new(20, 12)]));
        Assert.True((await service.Execute(id, gm, react)).IsSuccess); Assert.Equal(30, Character(await Read(), B).CurrentHp);
        pause = await Table(new(TableAction.Pause, "Correção aprovada em fixture")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var correct = await Table(new(TableAction.Correct, "Restaurar movimento e ataque de fixture", CheckpointRevision: 0));
        Assert.Equal("forbidden", (await service.PreviewTable(id, player, correct)).Error); Assert.Equal("forbidden", (await service.TableCheckpoints(id, player)).Error);
        var preview = await service.PreviewTable(id, gm, correct); Assert.Contains(preview.Value!.DependentActions, d => d.Contains("Jogador"));
        var beforeCorrect = await Read(); Assert.Equal("table_preview_required", (await service.Execute(id, gm, correct with { CommandId = Guid.NewGuid(), TableChange = correct.TableChange! with { Approval = "forjado" } })).Error);
        Assert.Equal(JsonSerializer.Serialize(beforeCorrect), JsonSerializer.Serialize(await Read()));
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.Execute(id, gm, correct))); Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        var after = await Read(); Assert.Equal(beforeCorrect.Revision + 1, after.Revision); Assert.Single(after.Table!.Corrections!);
        Assert.Contains(move.CommandId, after.Table.Corrections![0].InvalidatedCommands); Assert.Contains(react.CommandId, after.Table.Corrections![0].InvalidatedCommands);
        Assert.Contains(CombatProjection.Project(after, player.Id).Single().Events, e => e.Corrected);
        Assert.Equal(70, Character(after, B).CurrentHp); Assert.Equal(0, Encounter(after).Turn!.MovementSpent); Assert.True(Encounter(after).Turn!.MainAvailable);
        Assert.Equal(Encounter(beforeCorrect).RandomCursor, Encounter(after).RandomCursor); Assert.True(CombatProjection.Revision(after, player.Id, Encounter(after).Id) > CombatProjection.Revision(beforeCorrect, player.Id, Encounter(beforeCorrect).Id));
        resume = await Table(new(TableAction.Resume, "Preparar teste da revisão conhecida")); Assert.True((await service.Execute(id, gm, resume)).IsSuccess);
        var staleAttack = await Arena(new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"));
        pause = await Table(new(TableAction.Pause, "Migrar revisão conhecida")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var beforeMigration = await Read(); var profiles = Encounter(beforeMigration).Participants.Select(p => p.Profile.CharacterId == A ? p.Profile with { Attacks = [Attack() with { Version = "fixture-2", FixedDamage = [new(DamageType.Physical, 5)] }] } : p.Profile).ToArray();
        var migration = await Table(new(TableAction.MigrateEncounter, "Nova revisão explícita", EncounterId: Encounter(beforeMigration).Id, RuleVersion: CombatEngine.Version, Profiles: profiles));
        Assert.True((await service.Execute(id, gm, migration)).IsSuccess);
        Assert.True(ArenaProjection.Revision(await Read(), player.Id) > ArenaProjection.Revision(beforeMigration, player.Id));
        resume = await Table(new(TableAction.Resume, "Retomar depois da migração")); Assert.True((await service.Execute(id, gm, resume)).IsSuccess);
        Assert.Equal("stale_revision", (await service.Execute(id, player, staleAttack)).Error);
        pause = await Table(new(TableAction.Pause, "Teste da barreira de permissão")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var revoke = await Table(new(TableAction.SetController, "Revogação sintética", CharacterId: A, UserId: player.Id, Control: false)); Assert.True((await service.Execute(id, gm, revoke)).IsSuccess);
        Assert.Equal(A, (await Read()).Audit[^1].TargetId); Assert.Equal(player.Id, (await Read()).Audit[^1].SubjectUserId);
        Assert.Equal("forbidden", (await service.Execute(id, player, move)).Error); Assert.Empty((await service.TableCheckpoints(id, gm)).Value!);
        Assert.Equal("correction_barrier", (await service.PreviewTable(id, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: new(TableAction.Correct, "Não ultrapassar revogação", CheckpointRevision: 0)))).Error);
    }
    [PostgresFact]
    public async Task CheckpointAndGameplayRollbackTogetherWhenOutboxFails()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision($"checkpoint-{Guid.NewGuid():N}@dualidade.test", "Mestre", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System); var id = await store.Create(gm.Id, Guid.NewGuid(), "Rollback fixture", default);
        await using (var fail = db.CreateCommand($"ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_table_reject CHECK(campaign_id <> '{id}') NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            var command = new CampaignCommand(Guid.NewGuid(), 0, CampaignAction.Arena, ArenaChange: new(ArenaAction.SaveMap, Reason: "Fixture", Definition: new("map", "1", "Mapa", "fixture", new(new(0), new(12, 12, 8)), new(.5m), [])));
            await Assert.ThrowsAsync<PostgresException>(async () => await service.Execute(id, gm, command));
            await using var tx = await store.Begin(id, default); Assert.Equal(0, tx.State.Revision); Assert.Null(tx.State.Arena); Assert.Empty(await tx.Checkpoints(default)); Assert.Null(await tx.FindReceipt(gm.Id, command.CommandId, default));
        }
        finally { await using var reset = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_table_reject"); await reset.ExecuteNonQueryAsync(); }
    }
}
