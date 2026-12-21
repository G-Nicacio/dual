using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class StrahlCombatTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public Task RealCommandsPreviewAuthorizationReconnectRollbackAndConcurrentReplayAreAtomic() => Run(false);

    [PostgresFact]
    public Task MasterAmplifiedReactionIsPrivateAtomicAndReplayedOnce() => Run(true);

    private static async Task Run(bool specialization)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"strahl-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"strahl-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Strahl descartável", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null,
            AssetChange? asset = null, CombatChange? combat = null, Guid? user = null)
        {
            var r = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", TargetId: target, CampaignVisible: action == CampaignAction.CreateCharacter ? true : null,
                SheetChange: sheet, ResourceChange: resource, AssetChange: asset, CombatChange: combat, UserId: user));
            Assert.True(r.IsSuccess, r.Error); return r.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 100000),
                Attributes: StrahlCombatTests.Caster().Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: id == a ? 400 : 1000, CurrentEnergy: 4000, Reason: "Fixture"));
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 2,
                LimitAdjustment: -.025m, VitalPaymentEligible: true, Policies: id == a ? StrahlCombatTests.Caster().Resources!.Policies : []), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, RacialIdentity: StrahlCombatTests.Caster().RacialIdentity, Reason: "Fixture"));
        await Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [StrahlCombatTests.Definition]), Reason: "Fixture"));
        var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: player.Email)); Assert.True(invite.IsSuccess, invite.Error);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, a, user: player.Id);
        if (specialization)
        {
            var imported = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportTalents, TalentCatalog: StrahlSpecializationTests.Catalog, Reason: "Fixture")); Assert.True(imported.IsSuccess, imported.Error);
            foreach (var talent in StrahlSpecializationTests.Catalog)
            {
                var approval = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.AuthorizeTalentExecutor,
                    TalentPin: new(talent.Id, talent.Version), Reason: "Autorização operacional da fixture sintética"));
                Assert.True(approval.IsSuccess, approval.Error);
            }
            await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.AcquireTalent, TalentId: StrahlSpecializationTests.Catalog[3].Id));
            var masteries = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportMasteries, MasteryCatalog: [new(StrahlCombatTests.MasteryId, "Fixture", false, Public: true)], Reason: "Fixture")); Assert.True(masteries.IsSuccess, masteries.Error);
            await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.GrantMastery, MasteryId: StrahlCombatTests.MasteryId, Rank: 5, Reason: "Fixture"));
            await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(a, StrahlCombatTests.Strahl), CombatEngineTests.Profile(b, x: 5)]));
            await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == b ? 20 : 1)).ToArray()));
            async Task Arena(ArenaChange change) { var r = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Arena, ArenaChange: change)); Assert.True(r.IsSuccess, r.Error); }
            var map = new MapDefinition("c1-map", "test-1", "Fixture", "Fixture", new(new(-5, -5), new(20, 20, 8)), new(.5m), []);
            await Arena(new(ArenaAction.SaveMap, Definition: map, Reason: "Fixture"));
            await Arena(new(ArenaAction.OpenMap, MapId: map.Id, MapVersion: map.Version, EncounterId: (await Read()).Encounters!.Single().Id, Reason: "Fixture", Profiles: [new(a, SpatialTests.Body, [NavigationMode.Walk], "Fixture", PublicPosition: true), new(b, SpatialTests.Body, [NavigationMode.Walk], "Fixture", PublicPosition: true)]));
            var movement = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Arena, ArenaChange: new(ArenaAction.Move, ActorId: b, Destination: new(2, 0), Reason: "Fixture"));
            var route = await service.PreviewArena(campaign, gm, movement); Assert.True(route.IsSuccess, route.Error);
            movement = movement with { ArenaChange = movement.ArenaChange! with { PlanFingerprint = route.Value!.Plan!.Fingerprint } };
            Assert.True((await service.Execute(campaign, gm, movement)).IsSuccess);
            var window = await Read(); var frozenWindow = JsonSerializer.Serialize(window);
            service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
            var response = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(window, player.Id, null), CampaignAction.Combat, TargetId: a, CombatChange: new(CombatAction.React, ActorId: a, Defense: DefenseChoice.Opportunity, AttackId: "strahl", StrahlAmplified: true));
            var cost = await service.PreviewCombat(campaign, player, response); Assert.True(cost.IsSuccess, cost.Error);
            Assert.Equal(717, cost.Value!.VitalCost); Assert.Equal(LifeState.Dead, cost.Value.LifeAfter); Assert.Null(cost.Value.ActionCost); Assert.Equal(2, cost.Value.Strahl!.AmplificationRemaining);
            Assert.Equal(frozenWindow, JsonSerializer.Serialize(await Read()));
            await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_c1_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
            try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, response)); Assert.Equal(frozenWindow, JsonSerializer.Serialize(await Read())); }
            finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_c1_reject"); await remove.ExecuteNonQueryAsync(); }
            var replays = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.Execute(campaign, player, response))); Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
            var resolved = await Read(); var encounter = resolved.Encounters!.Single(); var paidSheet = resolved.Characters.Single(c => c.Id == a).Sheet!;
            Assert.Equal(1, paidSheet.Talents.Single().RemainingUses); Assert.Equal(0, paidSheet.CurrentEnergy); Assert.Equal(LifeState.Dead, paidSheet.Resources!.Health!.Life);
            Assert.True(encounter.Turn!.MainAvailable); Assert.Null(encounter.Pending);
            if (encounter.Events!.Single(evt => evt.Kind == "opportunity_attack").Hit) Assert.Null(resolved.Arena!.Instance!.Trajectory);
            else Assert.True(resolved.Arena!.Instance!.Trajectory!.NeedsConfirmation);
            Assert.Equal(window.Encounters!.Single().RandomCursor + 1, encounter.RandomCursor);
            Assert.Equal(new[] { "strahl_energy_committed", "opportunity_attack", "strahl_vital_settled" }, encounter.Events!.Where(evt => evt.Kind.StartsWith("strahl_") || evt.Kind == "opportunity_attack").Select(evt => evt.Kind));
            Assert.DoesNotContain("EnergyStock", JsonSerializer.Serialize(CombatProjection.Project(resolved, player.Id)));
            return;
        }
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(a, StrahlCombatTests.Strahl), CombatEngineTests.Profile(b, x: 60)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray()));
        var before = await Read(); var serialized = JsonSerializer.Serialize(before);
        var attack = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.Attack, ActorId: a, TargetId: b, AttackId: "strahl"));
        var preview = await service.PreviewCombat(campaign, player, attack); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(450, preview.Value!.VitalCost); Assert.Equal(4000, preview.Value.EnergyCost); Assert.Equal(LifeState.Dead, preview.Value.LifeAfter);
        Assert.Equal(serialized, JsonSerializer.Serialize(await Read()));
        var spoof = attack with { TargetId = b, CombatChange = attack.CombatChange! with { ActorId = b } };
        Assert.Equal("forbidden", (await service.Execute(campaign, player, spoof)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, attack with { CombatChange = attack.CombatChange! with { PhysicalRolls = [new(20, 20)] } })).Error);
        var plans = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.Execute(campaign, player, attack))); Assert.All(plans, r => Assert.True(r.IsSuccess, r.Error));
        var planned = await Read(); Assert.NotNull(planned.Encounters!.Single().Pending); Assert.Equal(4000, planned.Characters.Single(c => c.Id == a).Sheet!.CurrentEnergy);
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System); // reconexão sem estado de sessão local
        var reaction = new CampaignCommand(Guid.NewGuid(), planned.Revision, CampaignAction.Combat, TargetId: b,
            CombatChange: new(CombatAction.React, ActorId: b, Defense: DefenseChoice.Block, PhysicalRolls: [new(20, 15)], Reason: "Fixture"));
        Assert.Equal("forbidden", (await service.Execute(campaign, player, reaction)).Error);
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_strahl_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, reaction));
            Assert.Equal(JsonSerializer.Serialize(planned), JsonSerializer.Serialize(await Read()));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_strahl_reject"); await remove.ExecuteNonQueryAsync(); }
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.Execute(campaign, gm, reaction))); Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        var after = await Read(); var e = after.Encounters!.Single();
        Assert.Equal(planned.Revision + 1, after.Revision); Assert.Null(e.Pending); Assert.Single(e.Events!, e => e.Kind == "attack");
        Assert.Equal(1, e.Participants.Single(p => p.Profile.CharacterId == b).ReactionsUsed);
        var caster = after.Characters.Single(c => c.Id == a).Sheet!;
        Assert.Equal(LifeState.Dead, caster.Resources!.Health!.Life); Assert.Equal(0, caster.CurrentEnergy); Assert.Equal(0, caster.CurrentHp);
        Assert.Single(caster.Resources.Health.Parcels!); Assert.Equal(1, Assert.Single(caster.Resources.ManifestationOverloads!).Accumulations);
        Assert.Equal(planned.Encounters!.Single().RandomCursor + 1, e.RandomCursor);
        var privateEvents = e.Events!.Where(evt => evt.Kind.StartsWith("strahl_") || evt.Kind == "attack").Select(evt => evt.Kind).ToArray();
        Assert.Equal(new[] { "strahl_energy_committed", "attack", "strahl_vital_settled" }, privateEvents);
        await using var count = db.CreateCommand("SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2");
        count.Parameters.AddWithValue(campaign); count.Parameters.AddWithValue(reaction.CommandId); Assert.Equal(1L, await count.ExecuteScalarAsync());
    }
}
