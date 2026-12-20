using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class L10ArbitrationTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task ArbitrationUsesAuthenticatedAuthorityAtomicHistoryAndOutboxWithConcurrentReplay()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"l10-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"l10-player-{Guid.NewGuid():N}@dualidade.test", "Controlador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "L10 sintético", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        async Task<CampaignAck> Do(CampaignAction action, AssetChange? change = null, string? email = null, Guid? target = null, Guid? user = null)
        {
            var r = await service.Execute(id, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: action == CampaignAction.CreateCharacter ? "Sintético" : null, AssetChange: change, Email: email, TargetId: target, UserId: user));
            Assert.True(r.IsSuccess, r.Error); return r.Value!;
        }
        var invite = await Do(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(id, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var character = (await Do(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Do(CampaignAction.AssignCharacter, target: character, user: player.Id);
        await Do(CampaignAction.Assets, new(AssetAction.ImportCatalog, Catalog: new(Items: [new("tool", "1", "Ferramenta", ItemKind.Tool, "Fixture", true)]), Reason: "Fixture"));
        await Do(CampaignAction.Assets, new(AssetAction.CreateItem, Id: "item", CharacterId: character, ModelId: "tool", ModelVersion: "1", Reason: "Fixture"));
        var input = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.WearItem, Id: "item", Amount: 5, Reason: "Decisão fundamentada", Arbitration: L10ExceptionTests.Evidence));
        var beforeState = await Read(); var stable = JsonSerializer.Serialize(beforeState);
        Assert.True((await service.PreviewAssets(id, gm, input)).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var forbidden = input with { TargetId = character, AssetChange = input.AssetChange! with { Action = AssetAction.MoveItem, Amount = 0, Position = "mão" } };
        Assert.Equal("forbidden", (await service.PreviewAssets(id, player, forbidden)).Error);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_l10_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(id, gm, input)); Assert.Equal(stable, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_l10_reject"); await remove.ExecuteNonQueryAsync(); }
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.Execute(id, gm, input)));
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        var state = await Read(); Assert.Equal(input.ExpectedRevision + 1, state.Revision);
        Assert.Equal(95, state.Assets!.Items!.Single().Integrity);
        Assert.Single(state.Assets.History!, h => h.CommandId == input.CommandId);
        Assert.Equal(L10ExceptionTests.Evidence, state.Assets.History!.Last().Arbitration);
        Assert.Equal(gm.Id, state.Audit.Last().ActorId);
        Assert.Equal(L10ExceptionTests.Evidence, state.Audit.Last().Arbitration);
        var originalAudit = state.Audit.Last();
        async Task<CampaignCommand> Table(TableChange change)
        {
            var c = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: change);
            var preview = await service.PreviewTable(id, gm, c); Assert.True(preview.IsSuccess, preview.Error);
            return c with { TableChange = change with { Approval = preview.Value!.Approval } };
        }
        var pause = await Table(new(TableAction.Pause, "Pausa de fixture"));
        Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var correction = await Table(new(TableAction.Correct, "Correção sintética", CheckpointRevision: beforeState.Revision));
        Assert.True((await service.Execute(id, gm, correction)).IsSuccess);
        Assert.True((await service.Execute(id, gm, correction)).IsSuccess);
        Assert.True((await service.Execute(id, gm, input)).IsSuccess);
        var corrected = await Read();
        Assert.Single(corrected.Table!.Corrections!);
        Assert.Equal(originalAudit, corrected.Audit.Single(a => a.Id == originalAudit.Id));
        var projected = Assert.Single(AccessPolicy.Project(corrected, gm.Id)!.Assets!.ArbitrationAudit!);
        Assert.Equal(input.CommandId, projected.CommandId);
        Assert.Equal(new[] { correction.CommandId }, projected.RevertedByCorrections);
        var later = new CampaignCommand(Guid.NewGuid(), corrected.Revision, CampaignAction.Assets, AssetChange: input.AssetChange! with { Amount = 1 });
        Assert.True((await service.Execute(id, gm, later)).IsSuccess);
        var independent = AccessPolicy.Project(await Read(), gm.Id)!.Assets!.ArbitrationAudit!.Single(a => a.CommandId == later.CommandId);
        Assert.Empty(independent.RevertedByCorrections!);
        Assert.Equal(L10ExceptionTests.Evidence, corrected.Audit.Single(a => a.Id == originalAudit.Id).Arbitration);
        Assert.Equal(100, corrected.Assets!.Items!.Single().Integrity);
        Assert.Single(AccessPolicy.Project(corrected, gm.Id)!.Assets!.ArbitrationAudit!);
        Assert.Null(AccessPolicy.Project(corrected, player.Id)!.Assets!.ArbitrationAudit);
        await using (var evt = db.CreateCommand("SELECT event::text FROM campaign_events WHERE campaign_id=$1 AND command_id=$2"))
        { evt.Parameters.AddWithValue(id); evt.Parameters.AddWithValue(input.CommandId); Assert.Contains("PRIVATE_L10_SOURCE", (string)(await evt.ExecuteScalarAsync())!); }
        Assert.DoesNotContain("PRIVATE_L10_SOURCE", JsonSerializer.Serialize(AccessPolicy.Project(state, player.Id)));
        Assert.Equal("stale_revision", (await service.Execute(id, gm, input with { CommandId = Guid.NewGuid() })).Error);
        await Do(CampaignAction.RevokeCharacter, target: character, user: player.Id);
        Assert.DoesNotContain("PRIVATE_L10_SOURCE", JsonSerializer.Serialize(AccessPolicy.Project(await Read(), player.Id)));
        await using var audit = db.CreateCommand("SELECT count(*) FROM campaign_outbox o JOIN campaign_events e ON e.event_id=o.event_id WHERE o.campaign_id=$1 AND e.command_id=$2");
        audit.Parameters.AddWithValue(id); audit.Parameters.AddWithValue(input.CommandId);
        Assert.True(Convert.ToInt64(await audit.ExecuteScalarAsync()) > 0);
    }
}
