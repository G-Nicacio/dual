using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class RegenerationTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task VitalAndDeliberatePreviewRollbackConcurrentReplayReconnectPrivacyAndRevocation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"regen-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"regen-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var other = await accounts.Provision($"regen-other-{Guid.NewGuid():N}@dualidade.test", "Outro", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Regeneração sintética", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null,
            AssetChange? asset = null, CombatChange? combat = null, Guid? user = null)
        {
            var r = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, TargetId: target, Name: "Fixture", CampaignVisible: action == CampaignAction.CreateCharacter ? true : null,
                SheetChange: sheet, ResourceChange: resource, AssetChange: asset, CombatChange: combat is null ? null : combat with { Reason = combat.Reason ?? "Fixture" }, UserId: user));
            Assert.True(r.IsSuccess, r.Error); return r.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value; var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Attributes: CombatEngineTests.Sheet(320).Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 1000, CurrentEnergy: 5000, Reason: "Fixture"));
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 4), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, RacialIdentity: new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "REGEN_PRIVATE"), Reason: "Fixture"));
        Assert.True((await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportMasteries,
            MasteryCatalog: [new(RegenerationTests.Mastery, "Fixture", false, Public: true)], Reason: "Fixture"))).IsSuccess);
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.GrantMastery, MasteryId: RegenerationTests.Mastery, Rank: 5, Reason: "Fixture"));
        await Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [RegenerationTests.Definition with { Source = "REGEN_PRIVATE_DEFINITION", Mechanics = "REGEN_PRIVATE_MECHANICS" }]), Reason: "Fixture"));
        foreach (var (account, id) in new[] { (player, a), (other, b) })
        {
            var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: account.Email)); Assert.True(invite.IsSuccess, invite.Error);
            Assert.True((await service.Execute(campaign, account, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode))).IsSuccess);
            await Execute(CampaignAction.AssignCharacter, id, user: account.Id);
        }
        await Execute(CampaignAction.Resources, a, resource: new(ResourceAction.Health, Health: new(HealthAction.Damage, 1000, Origin: "REGEN_PRIVATE", Recovery: RecoveryOrigin.Conventional), Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Profiles: [CombatEngineTests.Profile(a) with { Regeneration = RegenerationTests.Pin }, CombatEngineTests.Profile(b, CombatEngineTests.Attack(damage: 350, bonus: 50) with { Recovery = RecoveryOrigin.Conventional }, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray()));
        var before = await Read();
        var end = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Combat, TargetId: a, CombatChange: new(CombatAction.EndTurn, ActorId: a));
        Assert.True((await service.Execute(campaign, player, end)).IsSuccess);
        var waiting = await Read(); var e = waiting.Encounters!.Single(); var w = e.RegenerationWindow!;
        Assert.Equal(before.Encounters!.Single().RandomCursor, e.RandomCursor); Assert.Equal(0, CombatEngineTests.Character(waiting, a).CurrentHp);
        Assert.NotNull(CombatProjection.Project(waiting, player.Id).Single().RegenerationWindow); Assert.Null(CombatProjection.Project(waiting, other.Id).Single().RegenerationWindow);
        Assert.DoesNotContain(AssetProjection.Project(waiting, other.Id, false)!.Definitions, d => d.Id == RegenerationTests.Id);
        var parcel = CombatEngineTests.Character(waiting, a).Resources!.Health!.Parcels!.Single().Id;
        var accept = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(waiting, player.Id, null), CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.ResolveRegeneration, ActorId: a, RegenerationWindowId: w.Id, RegenerationAccepted: true, Regeneration: new(100, [parcel], [])));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, other, accept)).Error); Assert.Equal("forbidden", (await service.Execute(campaign, other, accept)).Error);
        var physicalDecline = accept with
        {
            CommandId = Guid.NewGuid(),
            ExpectedRevision = waiting.Revision,
            CombatChange = new(CombatAction.ResolveRegeneration, Reason: "Fixture", ActorId: a, RegenerationWindowId: w.Id,
                RegenerationAccepted: false, PhysicalRolls: [new(20, 12)])
        };
        Assert.True((await service.PreviewCombat(campaign, gm, physicalDecline)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(waiting), JsonSerializer.Serialize(await Read()));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, player, physicalDecline)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, physicalDecline)).Error);
        var snapshot = JsonSerializer.Serialize(waiting); var preview = await service.PreviewCombat(campaign, player, accept);
        Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(350, preview.Value!.EnergyCost); Assert.Null(preview.Value.ActionCost); Assert.Equal(100, preview.Value.Regeneration!.HealedHp);
        Assert.DoesNotContain("REGEN_PRIVATE", JsonSerializer.Serialize(preview.Value)); Assert.Equal(snapshot, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT regen_fixture_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, accept)); Assert.Equal(snapshot, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT regen_fixture_reject"); await remove.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, accept))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var done = await Read(); Assert.Equal(100, CombatEngineTests.Character(done, a).CurrentHp); Assert.Equal(4650, CombatEngineTests.Character(done, a).CurrentEnergy);
        Assert.Single(CombatEngineTests.Character(done, a).Resources!.Regeneration!.Receipts!); Assert.DoesNotContain(done.Encounters!.Single().Events!, x => x.Kind == "death_save" || x.Kind == "regeneration_automatic");
        Assert.True((await service.Execute(campaign, player, end)).IsSuccess); Assert.Equal(done.Revision, (await Read()).Revision);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: b));
        var active = await Read(); var deliberate = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(active, player.Id, null), CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.Regenerate, ActorId: a, Regeneration: new(100, [parcel], [])));
        var p2 = await service.PreviewCombat(campaign, player, deliberate); Assert.True(p2.IsSuccess, p2.Error); Assert.Equal(188, p2.Value!.EnergyCost);
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, deliberate))), r => Assert.True(r.IsSuccess, r.Error));
        Assert.Equal(200, CombatEngineTests.Character(await Read(), a).CurrentHp); Assert.Equal(4462, CombatEngineTests.Character(await Read(), a).CurrentEnergy);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: a));
        Assert.Equal(300, CombatEngineTests.Character(await Read(), a).CurrentHp);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Attack, ActorId: b, TargetId: a, AttackId: "hit"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.React, ActorId: a, PhysicalRolls: [new(20, 15)]));
        var expertState = await Read(); var expert = expertState.Encounters!.Single().RegenerationWindow!;
        Assert.Equal(RegenerationMode.Expert, expert.Mode); var cursor = expertState.Encounters!.Single().RandomCursor;
        var expertView = CombatProjection.Project(expertState, player.Id).Single().Participants.Single(p => p.CharacterId == a).Regeneration!;
        var expertCommand = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(expertState, player.Id, null), CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.ResolveRegeneration, ActorId: a, RegenerationWindowId: expert.Id, RegenerationAccepted: true,
                Regeneration: new(200, expertView.Parcels.Select(p => p.Id).ToArray(), [])));
        var expertPreview = await service.PreviewCombat(campaign, player, expertCommand); Assert.True(expertPreview.IsSuccess, expertPreview.Error);
        Assert.Equal(450, expertPreview.Value!.EnergyCost); Assert.True(expertPreview.Value.SpendsReaction);
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, expertCommand))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var saved = await Read(); Assert.Equal(150, CombatEngineTests.Character(saved, a).CurrentHp); Assert.Equal(3862, CombatEngineTests.Character(saved, a).CurrentEnergy);
        Assert.Equal(cursor, saved.Encounters!.Single().RandomCursor); Assert.Equal(1, Assert.Single(CombatEngineTests.Character(saved, a).Resources!.Counters!).Value);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.End, Reason: "Fixture"));
        await Execute(CampaignAction.Resources, resource: new(ResourceAction.Rest, Rest: new(3600,
            [new(a, [new(0, 3600, ActivityKind.Repose)], Eligibility: RestEligibility.Short, ApprovalReason: "Fixture aprovada")]), Reason: "Fixture"));
        Assert.Equal(0, Assert.Single(CombatEngineTests.Character(await Read(), a).Resources!.Counters!).Value);
        Assert.Equal(150, CombatEngineTests.Character(await Read(), a).CurrentHp);
        var prepared = deliberate with { CommandId = Guid.NewGuid(), ExpectedRevision = CombatProjection.Revision(await Read(), player.Id, null) };
        await Execute(CampaignAction.RevokeCharacter, a, user: player.Id);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, prepared)).Error);
        Assert.DoesNotContain("REGEN_PRIVATE", JsonSerializer.Serialize(AccessPolicy.Project(await Read(), other.Id)));
    }
}
