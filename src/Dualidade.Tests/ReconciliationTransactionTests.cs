using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class ReconciliationTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task ContextualCostsPreviewConcurrencyReconnectPauseCorrectionAndRevocationStayTransactional()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User() => await accounts.Provision($"reconcile-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var gm = await User(); var player = await User();
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Reconciliation fixture", default); var character = Guid.NewGuid();
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var sheet = CombatEngineTests.Sheet();
        EnergyPolicy Policy(string id, bool known = true) => new(id, id, "fixture-1", EnergyCategory.Conventional, 100, known, Source: "fixture");
        sheet = sheet with { Resources = sheet.Resources! with { LimitAdjustment = 1, Policies = [Policy("a"), Policy("b"), Policy("HIDDEN_CONTEXT", false)] } };
        var fixture = (await Read()) with
        {
            Members = [new(gm.Id, CampaignRole.GameMaster, "Mestre"), new(player.Id, CampaignRole.Player, "Jogador")],
            Characters = [new(character, "Fixture", "", "", "", false, null, Sheet: sheet)],
            Access = [new(character, player.Id, true)]
        };
        await using (var set = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        { set.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); set.Parameters.AddWithValue(campaign); await set.ExecuteNonQueryAsync(); }
        async Task<CampaignCommand> Pay(string id) => new(Guid.NewGuid(), AccessPolicy.Project(await Read(), player.Id)!.Characters.Single().Revision,
            CampaignAction.Resources, TargetId: character, ResourceChange: new(ResourceAction.Pay, PolicyIds: [id]));
        var command = await Pay("a"); var before = JsonSerializer.Serialize(await Read());
        var preview = await service.PreviewResources(campaign, player, command); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        Assert.Equal(100, sheet.CurrentEnergy - preview.Value!.Characters.Single().Sheet!.CurrentEnergy);
        var replies = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, player, command)));
        Assert.All(replies, result => Assert.True(result.IsSuccess, result.Error));
        Assert.Equal(fixture.Revision + 1, (await Read()).Revision);
        Assert.Equal(1, EnergyRules.OverloadFor((await Read()).Characters.Single().Sheet!.Resources!, Policy("a")));
        Assert.Equal(900, (await Read()).Characters.Single().Sheet!.CurrentEnergy);
        var b = await Pay("b"); var bPreview = await service.PreviewResources(campaign, player, b);
        Assert.Equal(100, (await Read()).Characters.Single().Sheet!.CurrentEnergy - bPreview.Value!.Characters.Single().Sheet!.CurrentEnergy);
        Assert.True((await service.Execute(campaign, player, b)).IsSuccess);
        Assert.Equal("stale_revision", (await service.Execute(campaign, player, b with { CommandId = Guid.NewGuid() })).Error);
        var reopened = await Read(); var view = AccessPolicy.Project(reopened, player.Id)!;
        var packet = new ProjectionStream("reconnect").Next(view)!; Assert.True(packet.Reset);
        Assert.DoesNotContain("HIDDEN_CONTEXT", JsonSerializer.Serialize(packet));
        Assert.Equal(1, view.Characters.Single().Sheet!.Resources!.Policies.Single(p => p.Id == "a").Overload);
        Assert.Equal("forbidden", (await service.PreviewResources(campaign, player, (await Pay("a")) with
        { ResourceChange = new(ResourceAction.Pay, PolicyIds: ["a"], Overloads: [new("a", 0)]) })).Error);
        Assert.Equal("energy_policy_unavailable", (await service.PreviewResources(campaign, player, await Pay("HIDDEN_CONTEXT"))).Error);
        async Task<CampaignCommand> Table(TableChange change)
        {
            var c = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: change);
            var p = await service.PreviewTable(campaign, gm, c); Assert.True(p.IsSuccess, p.Error);
            return c with { TableChange = change with { Approval = p.Value!.Approval } };
        }
        Assert.True((await service.Execute(campaign, gm, await Table(new(TableAction.Pause, "Fixture pause")))).IsSuccess);
        Assert.Equal("session_paused", (await service.Execute(campaign, player, await Pay("a"))).Error);
        // A receipt remains a receipt even while paused, with no new charge.
        Assert.True((await service.Execute(campaign, player, command)).IsSuccess);
        var correct = await Table(new(TableAction.Correct, "Restore complete contextual state", CheckpointRevision: 0));
        Assert.True((await service.Execute(campaign, gm, correct)).IsSuccess);
        var restored = (await Read()).Characters.Single().Sheet!;
        Assert.Equal(1000, restored.CurrentEnergy); Assert.Empty(restored.Resources!.ManifestationOverloads ?? []);
        Assert.Single((await Read()).Table!.Corrections!);
        var revoke = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.RevokeCharacter, TargetId: character, UserId: player.Id);
        Assert.True((await service.Execute(campaign, gm, revoke)).IsSuccess);
        Assert.False((await service.Execute(campaign, player, command)).IsSuccess);
        Assert.Equal(1000, (await Read()).Characters.Single().Sheet!.CurrentEnergy);
    }
}
