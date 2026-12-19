using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class TrwanieActivationTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task ControllerActivationPreviewReplayAndMaintenanceSurviveReconnection()
    {
        const string id = "test-trwanie", mastery = "test-divine-fixture-mastery", activation = "test-trwanie-act", upkeep = "test-trwanie-upkeep";
        var pin = new DefinitionPin(id, "test-1");
        var definition = new ManifestationDefinition(id, pin.Version, "Trwanie", "", "", ManifestationCategory.Racial,
            new(EntityKind.Character), new([], MasteryId: mastery, Eligible: true, Known: true), new(ActivationKind.Active, "bonus"),
            new("self", Resolution: ResolutionKind.Automatic, Trwanie: true), new(Unit: "globalRound", Tick: "end", Termination: "encounter"), [], "Fixture",
            Verified: true, Visibility: AssetVisibility.Controller, EnergyPolicyIds: [activation], MaintenancePolicyIds: [upkeep]);
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"trwanie-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"trwanie-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var other = await accounts.Provision($"trwanie-other-{Guid.NewGuid():N}@dualidade.test", "Outro", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Trwanie descartável", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null,
            AssetChange? asset = null, CombatChange? combat = null, Guid? user = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, CampaignVisible: action == CampaignAction.CreateCharacter ? true : null,
                SheetChange: sheet, ResourceChange: resource, AssetChange: asset, CombatChange: combat, UserId: user));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var actor in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, actor, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, actor, new(SheetAction.Configure, Secrets: new(EnergyStock: 1000000),
                Attributes: CombatEngineTests.Sheet().Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, actor, new(SheetAction.SetResourceSnapshot, CurrentHp: CombatEngineTests.Sheet().CurrentHp, CurrentEnergy: 20000, Reason: "Fixture"));
            EnergyPolicy[] policies = actor == a ? [new(activation, "Ativação", pin.Version, EnergyCategory.Conventional, 3000, KnownToController: true, Source: "Fixture", ManifestationId: id),
                new(upkeep, "Manutenção", pin.Version, EnergyCategory.Conventional, 400, KnownToController: true, SurchargeApplies: false, Maintenance: true, Source: "Fixture", ManifestationId: id)] : [];
            await Execute(CampaignAction.Resources, actor, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 2, Policies: policies), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, RacialIdentity: new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"), Reason: "Fixture"));
        var imported = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportMasteries, MasteryCatalog: [new(mastery, "Fixture", false, Public: true)], Reason: "Fixture"));
        Assert.True(imported.IsSuccess, imported.Error);
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.GrantMastery, MasteryId: mastery, Rank: 5, Reason: "Fixture"));
        await Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition]), Reason: "Fixture"));
        foreach (var (account, actor) in new[] { (player, a), (other, b) })
        {
            var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: account.Email));
            Assert.True(invite.IsSuccess, invite.Error);
            Assert.True((await service.Execute(campaign, account, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode))).IsSuccess);
            await Execute(CampaignAction.AssignCharacter, actor, user: account.Id);
        }
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(a) with { Trwanie = pin }, CombatEngineTests.Profile(b, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(actor => new DiceRoll(20, actor == a ? 20 : 1)).ToArray()));
        var before = await Read(); var frozen = JsonSerializer.Serialize(before);
        decimal? Energy(CampaignState state) => CombatEngineTests.Character(state, a).CurrentEnergy;
        Assert.Equal(20000m, Energy(before));
        var command = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Combat, TargetId: a, CombatChange: new(CombatAction.ActivateTrwanie, ActorId: a));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, other, command)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, other, command)).Error);
        var preview = await service.PreviewCombat(campaign, player, command);
        Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(3750m, preview.Value!.EnergyCost); Assert.Equal(CombatCost.Bonus, preview.Value!.ActionCost);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_trwanie_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, command));
            Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        }
        finally
        {
            await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_trwanie_reject"); await remove.ExecuteNonQueryAsync();
        }
        // O mesmo comando, repetido por clientes concorrentes, deve ter um único efeito.
        var replays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, command)));
        Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var active = await Read(); var encounter = active.Encounters!.Single();
        Assert.Equal(before.Revision + 1, active.Revision); Assert.Equal(16250m, Energy(active));
        Assert.False(encounter.Turn!.BonusAvailable); Assert.True(encounter.Turn!.MainAvailable);
        Assert.NotNull(encounter.Participants.Single(p => p.Profile.CharacterId == a).Trwanie);
        Assert.True(CombatProjection.Project(active, player.Id).Single().Participants.Single(p => p.CharacterId == a).Trwanie?.Active == true);
        var hidden = CombatProjection.Project(active, other.Id).Single();
        Assert.Null(hidden.Participants.Single(p => p.CharacterId == a).Trwanie);
        Assert.DoesNotContain(id, JsonSerializer.Serialize(hidden));
        Assert.DoesNotContain(id, JsonSerializer.Serialize(AccessPolicy.Project(active, other.Id)));
        Assert.DoesNotContain("trwanie_activated", JsonSerializer.Serialize(hidden));
        var retry = await service.Execute(campaign, player, command); Assert.True(retry.IsSuccess, retry.Error);
        Assert.Equal(active.Revision, (await Read()).Revision);
        for (var round = 1; round <= 2; round++)
        {
            foreach (var actor in new[] { a, b }) await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
            var next = await Read(); Assert.Equal(round == 1 ? 16250m : 15750m, Energy(next));
            Assert.Equal(round + 1, next.Encounters!.Single().Round);
        }
        var final = await Read();
        Assert.Single(final.Encounters!.Single().Events!, e => e.Kind == "trwanie_upkeep");
        Assert.Single(final.Encounters!.Single().Events!, e => e.Kind == "trwanie_activated");
        var stop = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(final, player.Id, null), CampaignAction.Combat, TargetId: a, CombatChange: new(CombatAction.DeactivateTrwanie, ActorId: a));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, other, stop)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, other, stop)).Error);
        var stopPreview = await service.PreviewCombat(campaign, player, stop);
        Assert.True(stopPreview.IsSuccess, stopPreview.Error);
        Assert.Equal(CombatCost.Free, stopPreview.Value!.ActionCost);
        Assert.Equal(0m, stopPreview.Value!.EnergyCost);
        Assert.Equal(JsonSerializer.Serialize(final), JsonSerializer.Serialize(await Read()));
        var stops = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, stop)));
        Assert.All(stops, r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var stopped = await Read(); var stoppedEncounter = stopped.Encounters!.Single();
        Assert.Equal(final.Revision + 1, stopped.Revision);
        Assert.Equal(15750m, Energy(stopped));
        Assert.Equal(final.Encounters!.Single().Turn, stoppedEncounter.Turn);
        Assert.Null(stoppedEncounter.Participants.Single(p => p.Profile.CharacterId == a).Trwanie);
        Assert.Single(stoppedEncounter.Events!, e => e.Kind == "trwanie_ended");
        Assert.True(CombatProjection.Project(stopped, player.Id).Single().Participants.Single(p => p.CharacterId == a).Trwanie?.Active == false);
        Assert.DoesNotContain("trwanie_ended", JsonSerializer.Serialize(CombatProjection.Project(stopped, other.Id)));
        foreach (var actor in new[] { a, b }) await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
        var after = await Read();
        Assert.Equal(15750m, Energy(after));
        Assert.Single(after.Encounters!.Single().Events!, e => e.Kind == "trwanie_upkeep");
        await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: a, Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Attack, ActorId: b, TargetId: a, AttackId: "hit", Reason: "Fixture"));
        var window = await Read(); var pending = window.Encounters!.Single().Pending!;
        var cursor = window.Encounters!.Single().RandomCursor;
        var reactive = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(window, player.Id, null), CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.ActivateReactiveTrwanie, ActorId: a, TrwanieWindowId: pending.Plan.Id));
        var reactivePreview = await service.PreviewCombat(campaign, player, reactive); Assert.True(reactivePreview.IsSuccess, reactivePreview.Error);
        Assert.True(reactivePreview.Value!.SpendsReaction); Assert.Equal(3750, reactivePreview.Value.EnergyCost);
        Assert.Equal(JsonSerializer.Serialize(window), JsonSerializer.Serialize(await Read()));
        await using (var rejectReaction = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_trwanie_reaction_reject CHECK(false) NOT VALID")) await rejectReaction.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, reactive)); Assert.Equal(JsonSerializer.Serialize(window), JsonSerializer.Serialize(await Read())); }
        finally { await using var removeReaction = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_trwanie_reaction_reject"); await removeReaction.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, reactive))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var committed = await Read(); Assert.Equal(cursor, committed.Encounters!.Single().RandomCursor);
        Assert.Equal(12000, Energy(committed)); Assert.True(committed.Encounters!.Single().Pending!.TrwanieReactionUsed);
        Assert.Equal(1, committed.Encounters!.Single().Participants.Single(p => p.Profile.CharacterId == a).ReactionsUsed);
        Assert.DoesNotContain("test-trwanie", JsonSerializer.Serialize(CombatProjection.Project(committed, other.Id)));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.React, ActorId: a, PhysicalRolls: [new(20, 15)], Reason: "Fixture"));
        var hit = (await Read()).Characters.Single(c => c.Id == a).Sheet!;
        Assert.Equal(70, hit.CurrentHp); Assert.Equal(40, Assert.Single(hit.Resources!.Health!.Trwanie!.Impacts).Components.Sum(c => c.Amount));
    }
}
