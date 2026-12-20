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
public sealed partial class RacialArsenalPersistenceTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task DoskonaloscPreviewRollbackConcurrentReceiptReconnectPauseAndRevocationUseOneTransaction()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var users = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await users.Provision($"l09-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await users.Provision($"l09-owner-{Guid.NewGuid():N}@dualidade.test", "Dono", "fixture_password_only_42!");
        var third = await users.Provision($"l09-third-{Guid.NewGuid():N}@dualidade.test", "Terceiro", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "L09 sintética descartável", default);
        var fixture = RacialArsenalTests.Ready() with
        {
            Id = id,
            Members = [new(gm.Id, CampaignRole.GameMaster), new(player.Id, CampaignRole.Player), new(third.Id, CampaignRole.Player)],
            Access = [new(A, player.Id, true), new(B, third.Id, true)]
        };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(id); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        var before = await Read(); var stable = JsonSerializer.Serialize(before);
        var command = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Combat, TargetId: A,
            CombatChange: RacialArsenalTests.Use(RacialCapabilityKind.Doskonalosc));
        Assert.Equal("forbidden", (await service.PreviewCombat(id, third, command)).Error);
        var preview = await service.PreviewCombat(id, player, command); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(1875, preview.Value!.EnergyCost); Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        Assert.DoesNotContain("fixture-racial-", JsonSerializer.Serialize(AssetProjection.Project(before, third.Id, false)));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT l09_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(id, player, command)); Assert.Equal(stable, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT l09_reject"); await remove.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(id, player, command))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        Assert.True((await service.Execute(id, player, command)).IsSuccess);
        var active = await Read(); Assert.Equal(7125, Character(active, A).CurrentEnergy); Assert.Single(Character(active, A).Resources!.Arsenal!.Active);
        Assert.Equal(Encounter(before).RandomCursor, Encounter(active).RandomCursor);
        var pauseInput = new CampaignCommand(Guid.NewGuid(), active.Revision, CampaignAction.Table, TableChange: new(TableAction.Pause, "Fixture"));
        var pausedPreview = await service.PreviewTable(id, gm, pauseInput); Assert.True(pausedPreview.IsSuccess, pausedPreview.Error);
        Assert.True((await service.Execute(id, gm, pauseInput with { TableChange = pauseInput.TableChange! with { Approval = pausedPreview.Value!.Approval } })).IsSuccess);
        var paused = await Read(); var end = command with
        {
            CommandId = Guid.NewGuid(),
            ExpectedRevision = CombatProjection.Revision(paused, player.Id, null),
            CombatChange = RacialArsenalTests.Use(RacialCapabilityKind.Doskonalosc, new(RacialArsenalTests.Pin(RacialCapabilityKind.Doskonalosc), End: true, ActiveId: Character(active, A).Resources!.Arsenal!.Active[0].Id))
        };
        Assert.False((await service.Execute(id, player, end)).IsSuccess); Assert.Equal(7125, Character(await Read(), A).CurrentEnergy);
        var correction = await service.PreviewTable(id, gm, new(Guid.NewGuid(), paused.Revision, CampaignAction.Table, TableChange: new(TableAction.Correct, "Fixture", CheckpointRevision: 0)));
        Assert.Equal("racial_correction_barrier", correction.Error);
        Assert.True((await service.Execute(id, gm, new(Guid.NewGuid(), paused.Revision, CampaignAction.RevokeCharacter, TargetId: A, UserId: player.Id))).IsSuccess);
        Assert.Equal("forbidden", (await service.Execute(id, player, command)).Error);
    }

    [PostgresFact]
    public async Task BloodEvidenceIsGmOnlyAndPreviewNeverReleasesTrackingBeforeConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var users = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await users.Provision($"l09-blood-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var owner = await users.Provision($"l09-blood-player-{Guid.NewGuid():N}@dualidade.test", "Dono", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "L09 rastreio sintético", default);
        var fixture = RacialArsenalTests.Ready(RacialOrigin.PureDemon) with { Id = id, Members = [new(gm.Id, CampaignRole.GameMaster), new(owner.Id, CampaignRole.Player)], Access = [new(A, owner.Id, true)] };
        fixture = fixture with { Characters = fixture.Characters.Select(c => c with { CampaignVisible = false }).ToList() };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(id); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        var blood = new CampaignCommand(Guid.NewGuid(), fixture.Revision, CampaignAction.Assets, AssetChange: new(AssetAction.RecordBloodSample,
            BloodSample: new("blood", A, B, "L09_RESERVED_BLOOD", Guid.Empty), Reason: "Fixture"));
        Assert.Equal("forbidden", (await service.Execute(id, owner, blood)).Error);
        Assert.True((await service.Execute(id, gm, blood)).IsSuccess);
        var state = await Read(); var command = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(state, owner.Id, null), CampaignAction.Combat, TargetId: A,
            CombatChange: RacialArsenalTests.Use(RacialCapabilityKind.Blutspur, new(RacialArsenalTests.Pin(RacialCapabilityKind.Blutspur), BloodSampleId: "blood")));
        var preview = await service.PreviewCombat(id, owner, command); Assert.True(preview.IsSuccess, preview.Error);
        Assert.DoesNotContain("L09_RESERVED_BLOOD", JsonSerializer.Serialize(preview.Value));
        Assert.Empty(RacialArsenalProjection.Project(await Read(), Encounter(state), owner.Id).Tracks);
        Assert.True((await service.Execute(id, owner, command)).IsSuccess); state = await Read();
        var projected = RacialArsenalProjection.Project(state, Encounter(state), owner.Id);
        Assert.Equal(new Position3(10), Assert.Single(projected.Tracks).ExactPosition);
        Assert.DoesNotContain(B.ToString(), JsonSerializer.Serialize(projected));
        Assert.DoesNotContain("L09_RESERVED_BLOOD", JsonSerializer.Serialize(AccessPolicy.Project(state, owner.Id)));
    }
}
