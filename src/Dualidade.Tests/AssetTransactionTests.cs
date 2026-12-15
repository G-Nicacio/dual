using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class AssetTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task LegacyEquipmentSeparationHasPurePreviewAndOneCommitUnderConcurrentReplay()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision($"split-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de pilha legada", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, AssetChange? change = null)
        {
            var r = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", AssetChange: change)); Assert.True(r.IsSuccess, r.Error); return r.Value!;
        }
        var character = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.Assets, new(AssetAction.ImportCatalog, Catalog: new(Items: [new("weapon", "test-1", "Arma sintética", ItemKind.Weapon, "fixture", true, WeightKg: 2)]), Reason: "Fixture"));
        await Execute(CampaignAction.Assets, new(AssetAction.CreateItem, Id: "old", ModelId: "weapon", ModelVersion: "test-1", CharacterId: character, Ammunition: 7, Reason: "Fixture"));
        // Representa um snapshot gravado pela versão anterior; a API corrigida não cria esse estado.
        await using (var seed = db.CreateCommand("UPDATE app_campaigns SET state=jsonb_set(state,'{Assets,Items,0,Quantity}','2'::jsonb) WHERE id=$1"))
        { seed.Parameters.AddWithValue(campaign); await seed.ExecuteNonQueryAsync(); }
        var before = JsonSerializer.Serialize(await Read());
        var input = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Assets, AssetChange: new(AssetAction.SeparateEquipment, Id: "old", Reason: "Mestre confirma o estado por peça"));
        var preview = await service.PreviewAssets(campaign, gm, input); Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(2, preview.Value!.Assets!.Items.Length);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        var repeated = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, gm, input))); Assert.All(repeated, r => Assert.True(r.IsSuccess, r.Error));
        var state = await Read(); Assert.Equal(input.ExpectedRevision + 1, state.Revision); Assert.Equal(2, state.Assets!.Items!.Length);
        Assert.All(state.Assets.Items, i => Assert.Equal(1, i.Quantity)); Assert.Equal(7, state.Assets.Items.Sum(i => i.Ammunition));
        Assert.Equal(4, InventoryRules.TotalWeight(state.Assets.Items).Value); Assert.Single(state.Assets.History!, h => h.Action == "SeparateEquipment");
    }
    [PostgresFact]
    public async Task InventoryPreviewReplayPrivacyRollbackAndPermissionBeforeReceipt()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate(); var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"assets-gm-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"assets-a-{Guid.NewGuid():N}@dualidade.test", "Controlador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de patrimônio", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, Guid? user = null, AssetChange? change = null, string? email = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", TargetId: target, UserId: user, Email: email, AssetChange: change));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var character = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.AssignCharacter, character, player.Id);
        await Execute(CampaignAction.Assets, change: new(AssetAction.ImportCatalog, Catalog: new(Items: [new("consumable", "test-1", "Consumível sintético", ItemKind.Consumable, "fixture", true, AssetVisibility.Controller)]), Reason: "Fixture"));
        await Execute(CampaignAction.Assets, change: new(AssetAction.CreateItem, Id: "copy", CharacterId: character, ModelId: "consumable", ModelVersion: "test-1", Quantity: 2, Reason: "Fixture"));
        var revision = (await Read()).Characters.Single().Revision;
        var input = new CampaignCommand(Guid.NewGuid(), revision, CampaignAction.Assets, TargetId: character, AssetChange: new(AssetAction.ConsumeItem, Id: "copy", Reason: "Consumo sintético"));
        var before = JsonSerializer.Serialize(await Read());
        Assert.True((await service.PreviewAssets(campaign, player, input)).IsSuccess); Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, player, input)));
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        var state = await Read(); Assert.Equal(1, state.Assets!.Items!.Single().Quantity); Assert.Equal(revision + 1, state.Characters.Single().Revision);
        var projected = JsonSerializer.Serialize(AccessPolicy.Project(state, player.Id));
        await Execute(CampaignAction.Assets, change: new(AssetAction.WearItem, Id: "copy", Amount: 5, Reason: "PRIVATE_WEAR_SOURCE"));
        Assert.Equal(projected, JsonSerializer.Serialize(AccessPolicy.Project(await Read(), player.Id)));
        state = await Read(); var stable = JsonSerializer.Serialize(state);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_asset_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.ConsumeItem, Id: "copy", Reason: "Falha injetada"))));
            Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_asset_reject"); await remove.ExecuteNonQueryAsync(); }
        await Execute(CampaignAction.RevokeCharacter, character, player.Id);
        Assert.Equal("not_found", (await service.Execute(campaign, player, input)).Error);
        Assert.Empty(AccessPolicy.Project(await Read(), player.Id)!.Assets!.Items);
        await using var audit = db.CreateCommand("SELECT rule_version FROM campaign_events WHERE campaign_id=$1 AND command_id=$2");
        audit.Parameters.AddWithValue(campaign); audit.Parameters.AddWithValue(input.CommandId); Assert.Equal("assets-2", await audit.ExecuteScalarAsync());
    }
}
