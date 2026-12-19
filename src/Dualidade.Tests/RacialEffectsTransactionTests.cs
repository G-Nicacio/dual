using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class RacialEffectsTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task SolarAndCorrosionBoundaryRollbackReplayReconnectAndPrivateProjection()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"racial-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"racial-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Ambiente sintético L07", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null,
            CombatChange? combat = null, Guid? user = null, string? email = null)
        {
            var r = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, TargetId: target, Name: "Fixture",
                SheetChange: sheet, ResourceChange: resource, CombatChange: combat is null ? null : combat with { Reason = combat.Reason ?? "Fixture" }, UserId: user, Email: email));
            Assert.True(r.IsSuccess, r.Error); return r.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Attributes: CombatEngineTests.Sheet(320).Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 1000, CurrentEnergy: id == b ? 1200 : 1000, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.RecordRacialIdentity,
                RacialIdentity: new(id == a ? RacialOrigin.PureGoddess : RacialOrigin.PureDemon, id == a ? RacialEnergyNature.Divine : RacialEnergyNature.Demonic, null, "RACIAL_PRIVATE"), Reason: "Fixture"));
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 4,
                Policies: [new("upkeep", "Fixture", "test-1", EnergyCategory.Conventional, 400, SurchargeApplies: false, Maintenance: true, Source: "RACIAL_PRIVATE")]), Reason: "Fixture"));
        }
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, a, user: player.Id);
        var exposure = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Resources, TargetId: b,
            ResourceChange: new(ResourceAction.SetSolarExposure, Reason: "Fixture", Exposure: new(SolarIncidence.Direct, "RACIAL_PRIVATE")));
        var initial = JsonSerializer.Serialize(await Read());
        Assert.True((await service.PreviewResources(campaign, gm, exposure)).IsSuccess); Assert.Equal(initial, JsonSerializer.Serialize(await Read()));
        Assert.Equal("forbidden", (await service.Execute(campaign, player, exposure with { TargetId = a })).Error);
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, gm, exposure))), r => Assert.True(r.IsSuccess, r.Error));
        await Execute(CampaignAction.Resources, b, resource: new(ResourceAction.RegisterTimedEffect,
            Effect: new("upkeep", b, TimedEffectKind.Maintenance, 40, 10, 10, "upkeep", Source: "RACIAL_PRIVATE"), Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(a),
            CombatEngineTests.Profile(b, CombatEngineTests.Attack(damage: 100) with { FixedDamage = [new(DamageType.Cursed, 100)] }, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray(), Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: a));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Attack, ActorId: b, TargetId: a, AttackId: "hit"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.React, ActorId: a, PhysicalRolls: [new(20, 15)]));
        var before = await Read(); var frozen = JsonSerializer.Serialize(before);
        var boundary = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.Combat, CombatChange: new(CombatAction.EndTurn, ActorId: b, Reason: "Fixture"));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT racial_fixture_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, boundary)); Assert.Equal(frozen, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT racial_fixture_reject"); await remove.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, gm, boundary))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var paused = await Read(); Assert.Equal(10, paused.Timeline!.Seconds); Assert.NotNull(paused.Timeline.Decision);
        Assert.Equal(200, paused.Characters.Single(c => c.Id == b).Sheet!.CurrentEnergy);
        Assert.Equal(885, paused.Characters.Single(c => c.Id == a).Sheet!.CurrentHp);
        Assert.DoesNotContain("RACIAL_PRIVATE", JsonSerializer.Serialize(AccessPolicy.Project(paused, player.Id)));
        Assert.DoesNotContain(b.ToString(), JsonSerializer.Serialize(AccessPolicy.Project(paused, player.Id)));
        await Execute(CampaignAction.Resources, b, resource: new(ResourceAction.SetBalance, Balance: 500, Reason: "Saldo sintético para retomada"));
        await Execute(CampaignAction.Resources, resource: new(ResourceAction.ResolveDecision, EffectId: "upkeep", Approve: true, Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.ContinueRound, Reason: "Fixture"));
        var resumed = await Read(); Assert.Equal(10, resumed.Timeline!.Seconds); Assert.Equal(2, resumed.Encounters!.Single().Round);
        Assert.Equal(100, resumed.Characters.Single(c => c.Id == b).Sheet!.CurrentEnergy);
        var goddess = resumed.Characters.Single(c => c.Id == a).Sheet!;
        Assert.Equal(885, goddess.CurrentHp); Assert.Equal(2, Assert.Single(goddess.Resources!.RacialEffects!.Corrosions!).Remaining);
        Assert.Equal(1200, resumed.Characters.Single(c => c.Id == b).Sheet!.Resources!.RacialEffects!.LastSolarTick!.BeforeEnergy);
        Assert.True((await service.Execute(campaign, gm, boundary)).IsSuccess); Assert.Equal(resumed.Revision, (await Read()).Revision);
    }
}
