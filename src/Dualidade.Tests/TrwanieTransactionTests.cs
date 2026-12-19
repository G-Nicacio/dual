using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class TrwanieTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task TrwaniePreviewRollbackConcurrentReplayReconnectAndP07SourceRemovalAreAtomic()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"trwanie-{Guid.NewGuid():N}@dualidade.test", "GM sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"trwanie-player-{Guid.NewGuid():N}@dualidade.test", "Jogador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Trwanie sintético", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resources = null, Guid? user = null, string? email = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, UserId: user, Email: email, SheetChange: sheet, ResourceChange: resources));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        var joined = await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode));
        Assert.True(joined.IsSuccess, joined.Error);
        var id = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.AssignCharacter, id, user: player.Id);
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
        var attributes = SheetRules.Create().Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? 320 : 10, NaturalBudgetCost = 0 }).ToArray();
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 10000), Attributes: attributes, Reason: "Fixture"));
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 600, CurrentEnergy: 0, Reason: "Fixture"));
        await Execute(CampaignAction.Resources, id, resources: new(ResourceAction.Initialize, Reason: "Fixture"));
        async Task<CampaignCommand> Health(HealthCommand h) => new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Resources, TargetId: id,
            ResourceChange: new(ResourceAction.Health, Health: h, Reason: "Fixture Trwanie"));
        var begin = await Health(new(HealthAction.BeginTrwanie, Origin: "TRWANIE_PRIVATE_SOURCE"));
        var before = JsonSerializer.Serialize(await Read());
        Assert.True((await service.PreviewResources(campaign, gm, begin)).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        var playerCommand = begin with { ExpectedRevision = (await Read()).Characters.Single().Revision };
        Assert.Equal("forbidden", (await service.Execute(campaign, player, playerCommand)).Error);
        Assert.Equal("forbidden", (await service.PreviewResources(campaign, player, playerCommand)).Error);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_trwanie_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, begin));
            Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_trwanie_reject"); await remove.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.Execute(campaign, gm, begin))), r => Assert.True(r.IsSuccess, r.Error));
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.AddModifier,
            Modifier: new("curse", AttributeKind.Constitution, ModifierLayer.Permanent, ModifierOperation.Add, -200), Reason: "Maldição sintética"));
        var hit = await Health(new(HealthAction.Damage, 200, Origin: "TRWANIE_PRIVATE_IMPACT"));
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.Execute(campaign, gm, hit))), r => Assert.True(r.IsSuccess, r.Error));
        var frozen = await Read(); var fs = frozen.Characters.Single().Sheet!;
        Assert.Equal(600, fs.CurrentHp); Assert.Equal(400, SheetRules.HpMaximum(fs)); Assert.Single(fs.Resources!.Health!.Trwanie!.Impacts);
        await Execute(CampaignAction.Resources, id, resources: new(ResourceAction.Health, Health: new(HealthAction.Heal, 500), Reason: "Cura descartada"));
        var projected = AccessPolicy.Project(await Read(), player.Id)!;
        Assert.True(projected.Characters.Single().Sheet!.Resources!.Frozen);
        Assert.Null(projected.Characters.Single().Sheet!.Resources!.Private);
        Assert.DoesNotContain("TRWANIE_PRIVATE", JsonSerializer.Serialize(projected));
        var end = await Health(new(HealthAction.EndTrwanie, Origin: "Fim arbitrado"));
        before = JsonSerializer.Serialize(await Read());
        var preview = await service.PreviewResources(campaign, gm, end); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(400, preview.Value!.Characters.Single().Sheet!.CurrentHp); Assert.Equal(600, preview.Value.Characters.Single().Sheet!.HpMaximum);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.Execute(campaign, gm, end))), r => Assert.True(r.IsSuccess, r.Error));
        var restored = (await Read()).Characters.Single().Sheet!;
        Assert.Equal(400, restored.CurrentHp); Assert.Equal(600, SheetRules.HpMaximum(restored)); Assert.Single(restored.Resources!.Health!.TrwanieSettlements!);
        await Execute(CampaignAction.Resources, resources: new(ResourceAction.AdvanceTime, Seconds: 30, Reason: "Rodadas posteriores"));
        restored = (await Read()).Characters.Single().Sheet!;
        Assert.Equal(400, restored.CurrentHp); Assert.Equal(600, SheetRules.HpMaximum(restored));
        await Execute(CampaignAction.Resources, id, resources: new(ResourceAction.Health,
            Health: new(HealthAction.Heal, 500, ParcelIds: [hit.CommandId.ToString("N")]), Reason: "Cura posterior"));
        Assert.Equal(600, (await Read()).Characters.Single().Sheet!.CurrentHp);
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.ExpireModifier, ModifierId: "curse", Reason: "Remoção completa"));
        restored = (await Read()).Characters.Single().Sheet!;
        Assert.Equal(1000, SheetRules.HpMaximum(restored)); Assert.Equal(600, restored.CurrentHp);
        Assert.True(Assert.Single(restored.Resources!.Health!.MaximumNeutralizations!).Released);
        Assert.Equal(400, restored.Resources.Health.UnattributedDeficit);
        await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.ExpireModifier, ModifierId: "curse", Reason: "Replay sem restauração duplicada"));
        Assert.Equal(1000, SheetRules.HpMaximum((await Read()).Characters.Single().Sheet!));
        await using var audit = db.CreateCommand("SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2");
        audit.Parameters.AddWithValue(campaign); audit.Parameters.AddWithValue(end.CommandId);
        Assert.Equal(1L, await audit.ExecuteScalarAsync());
    }
}
