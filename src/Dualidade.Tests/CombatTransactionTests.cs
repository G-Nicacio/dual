using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class CombatTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task CombatPreviewReplayConcurrentReactionRollbackAndRevocationAreAtomic()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"combat-gm-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"combat-player-{Guid.NewGuid():N}@dualidade.test", "Jogador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture combate", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null, CombatChange? combat = null, Guid? subject = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", TargetId: target, UserId: subject, SheetChange: sheet, ResourceChange: resource, CombatChange: combat));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 70, CurrentEnergy: 1000, Reason: "Fixture"));
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlOverride: 1), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, Reason: "Fixture", RacialIdentity: new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "Fixture")));
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordAscensionUsage, Reason: "Fixture", AscensionUsage: new(0)));
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordInactiveAscension, Reason: "Fixture"));
        var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: player.Email)); Assert.True(invite.IsSuccess);
        var join = await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode)); Assert.True(join.IsSuccess, join.Error);
        await Execute(CampaignAction.AssignCharacter, b, subject: player.Id);
        var pa = CombatEngineTests.Profile(a, CombatEngineTests.Attack(damage: 5)); var pb = CombatEngineTests.Profile(b, x: 1);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [pa, pb]));
        var order = new[] { a, b }.Order().ToArray();
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: order.Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray()));
        var attack = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.Attack, Reason: "Fixture", ActorId: a, TargetId: b, AttackId: "hit"));
        var frozen = JsonSerializer.Serialize(await Read());
        var preview = await service.PreviewCombat(campaign, gm, attack); Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(CombatCost.Main, preview.Value!.ActionCost);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var plans = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, gm, attack))); Assert.All(plans, r => Assert.True(r.IsSuccess, r.Error));
        var planned = await Read(); Assert.NotNull(planned.Encounters!.Single().Pending); Assert.True(planned.Encounters!.Single().Turn!.MainAvailable);
        Assert.Equal(attack.ExpectedRevision + 1, planned.Revision);
        var reaction = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(planned, player.Id, null), CampaignAction.Combat, TargetId: b,
            CombatChange: new(CombatAction.React, ActorId: b, Defense: DefenseChoice.Block));
        Assert.Equal("forbidden", (await service.Execute(campaign, player, reaction with { CombatChange = reaction.CombatChange! with { PhysicalRolls = [new(20, 20)] } })).Error);
        Assert.Equal(JsonSerializer.Serialize(planned), JsonSerializer.Serialize(await Read()));
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_combat_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, reaction));
            Assert.Equal(JsonSerializer.Serialize(planned), JsonSerializer.Serialize(await Read()));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_combat_reject"); await remove.ExecuteNonQueryAsync(); }
        var reactions = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, player, reaction))); Assert.All(reactions, r => Assert.True(r.IsSuccess, r.Error));
        var resolved = await Read(); Assert.Null(resolved.Encounters!.Single().Pending);
        Assert.Equal(planned.Encounters!.Single().RandomCursor + 1, resolved.Encounters!.Single().RandomCursor);
        Assert.Single(resolved.Encounters!.Single().Events!, e => e.Kind == "attack");
        Assert.Equal(1, resolved.Encounters!.Single().Participants.Single(p => p.Profile.CharacterId == b).ReactionsUsed);
        var ascension = new CampaignCommand(Guid.NewGuid(), resolved.Revision, CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.ActivateAscension, Reason: "Fixture", ActorId: a));
        var playerAscension = ascension with { TargetId = b, ExpectedRevision = CombatProjection.Revision(resolved, player.Id, null), CombatChange = ascension.CombatChange! with { ActorId = b } };
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, player, playerAscension)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, playerAscension)).Error);
        var ascensionPreview = await service.PreviewCombat(campaign, gm, ascension);
        Assert.True(ascensionPreview.IsSuccess, ascensionPreview.Error);
        Assert.Equal(CombatMovement.Maximum(resolved, resolved.Encounters!.Single(), a), ascensionPreview.Value!.MovementCost);
        Assert.Equal(0, ascensionPreview.Value!.EnergyCost);
        Assert.Equal(JsonSerializer.Serialize(resolved), JsonSerializer.Serialize(await Read()));
        Assert.True((await service.Execute(campaign, gm, ascension)).IsSuccess);
        Assert.True((await service.Execute(campaign, gm, ascension)).IsSuccess);
        var activated = await Read();
        Assert.Equal(resolved.Revision + 1, activated.Revision);
        Assert.True(activated.Characters.Single(c => c.Id == a).Sheet!.ConventionalAscensionActive);
        Assert.Equal(0, activated.Encounters!.Single().Turn!.MovementRemaining);
        Assert.Single(activated.Encounters!.Single().Events!, e => e.Kind == "ascension_activated");
        await Execute(CampaignAction.Combat, combat: new(CombatAction.End, Reason: "Fixture"));
        var ended = (await Read()).Characters.Single(c => c.Id == a).Sheet!;
        Assert.False(ended.ConventionalAscensionActive);
        Assert.Equal(1, ended.AscensionUsage!.SpentRounds);
        await Execute(CampaignAction.RevokeCharacter, b, subject: player.Id);
        Assert.Equal("not_found", (await service.Execute(campaign, player, reaction)).Error);
        await using var audit = db.CreateCommand("SELECT rule_version FROM campaign_events WHERE campaign_id=$1 AND command_id=$2");
        audit.Parameters.AddWithValue(campaign); audit.Parameters.AddWithValue(reaction.CommandId);
        Assert.Equal(CombatEngine.Version, await audit.ExecuteScalarAsync());
    }

    [PostgresFact]
    public async Task ResurgenceCommandsRejectPrematureGrantWithoutMutation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"resurgence-gm-{Guid.NewGuid():N}@dualidade.test", "Mestre", "fixture_password_only_42!");
        var player = await accounts.Provision($"resurgence-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture Ressurgimento", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null, CombatChange? combat = null, Guid? subject = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", TargetId: target, UserId: subject, SheetChange: sheet, ResourceChange: resource, CombatChange: combat));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 70, CurrentEnergy: 1000, Reason: "Fixture"));
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlOverride: 1), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, Reason: "Fixture", RacialIdentity: new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "Fixture")));
        var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: player.Email));
        Assert.True(invite.IsSuccess, invite.Error);
        var join = await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode));
        Assert.True(join.IsSuccess, join.Error);
        await Execute(CampaignAction.AssignCharacter, a, subject: player.Id);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(a), CombatEngineTests.Profile(b, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray()));
        await Execute(CampaignAction.Resources, a, resource: new(ResourceAction.Health, Health: new(HealthAction.MarkDead), Reason: "Fixture"));
        var dead = await Read();
        var grant = new CampaignCommand(Guid.NewGuid(), dead.Revision, CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.GrantResurgence, Reason: "Fixture", TargetId: a, ResurgenceHistoryConfirmed: true));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, player, grant)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, grant)).Error);
        Assert.Equal("resurgence_peak_and_bot_required", (await service.PreviewCombat(campaign, gm, grant)).Error);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.Execute(campaign, gm, grant)));
        Assert.All(results, r => Assert.Equal("resurgence_peak_and_bot_required", r.Error));
        Assert.Equal(JsonSerializer.Serialize(dead), JsonSerializer.Serialize(await Read()));
    }

}
