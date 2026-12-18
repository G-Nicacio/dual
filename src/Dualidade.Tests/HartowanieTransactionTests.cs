using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class HartowanieTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task ControllerActivationPreviewReplayAndMaintenanceSurviveReconnection()
    {
        const string id = "test-hartowanie", mastery = "test-hartowanie-mastery", activation = "test-hart-act", upkeep = "test-hart-upkeep";
        var pin = new DefinitionPin(id, "test-1");
        var definition = new ManifestationDefinition(id, pin.Version, "Hartowanie", "", "", ManifestationCategory.Racial,
            new(EntityKind.Character), new([], MasteryId: mastery, Eligible: true, Known: true), new(ActivationKind.Active, "bonus"),
            new("self", Resolution: ResolutionKind.Automatic, Hartowanie: true), new(Unit: "sustained"), [], "Fixture",
            Verified: true, Visibility: AssetVisibility.Controller, EnergyPolicyIds: [activation], MaintenancePolicyIds: [upkeep]);
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"hart-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"hart-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var other = await accounts.Provision($"hart-other-{Guid.NewGuid():N}@dualidade.test", "Outro", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Hartowanie descartável", default);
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
            await Execute(CampaignAction.ChangeSheet, actor, new(SheetAction.Configure, Secrets: new(EnergyStock: 100000),
                Attributes: CombatEngineTests.Sheet().Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, actor, new(SheetAction.SetResourceSnapshot, CurrentHp: CombatEngineTests.Sheet().CurrentHp, CurrentEnergy: 1000, Reason: "Fixture"));
            EnergyPolicy[] policies = actor == a ? [new(activation, "Ativação", pin.Version, EnergyCategory.Conventional, 200, KnownToController: true, Source: "Fixture", ManifestationId: id),
                new(upkeep, "Manutenção", pin.Version, EnergyCategory.Conventional, 100, KnownToController: true, SurchargeApplies: false, Maintenance: true, Source: "Fixture", ManifestationId: id)] : [];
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
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(a) with { Hartowanie = pin }, CombatEngineTests.Profile(b, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(actor => new DiceRoll(20, actor == a ? 20 : 1)).ToArray()));
        var before = await Read(); var frozen = JsonSerializer.Serialize(before);
        decimal? Energy(CampaignState state) => CombatEngineTests.Character(state, a).CurrentEnergy;
        Assert.Equal(1000m, Energy(before));
        var command = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Combat, TargetId: a, CombatChange: new(CombatAction.ActivateHartowanie, ActorId: a));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, other, command)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, other, command)).Error);
        var preview = await service.PreviewCombat(campaign, player, command);
        Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(250m, preview.Value!.EnergyCost); Assert.Equal(CombatCost.Bonus, preview.Value!.ActionCost);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_hart_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, command));
            Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        }
        finally
        {
            await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_hart_reject"); await remove.ExecuteNonQueryAsync();
        }
        // O mesmo comando, repetido por clientes concorrentes, deve ter um único efeito.
        var replays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, command)));
        Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var active = await Read(); var encounter = active.Encounters!.Single();
        Assert.Equal(before.Revision + 1, active.Revision); Assert.Equal(750m, Energy(active));
        Assert.False(encounter.Turn!.BonusAvailable); Assert.True(encounter.Turn!.MainAvailable);
        Assert.NotNull(encounter.Participants.Single(p => p.Profile.CharacterId == a).Hartowanie);
        Assert.True(CombatProjection.Project(active, player.Id).Single().Participants.Single(p => p.CharacterId == a).HartowanieActive == true);
        var hidden = CombatProjection.Project(active, other.Id).Single();
        Assert.Null(hidden.Participants.Single(p => p.CharacterId == a).HartowanieActive);
        Assert.DoesNotContain(id, JsonSerializer.Serialize(hidden));
        Assert.DoesNotContain("hartowanie_activated", JsonSerializer.Serialize(hidden));
        var retry = await service.Execute(campaign, player, command); Assert.True(retry.IsSuccess, retry.Error);
        Assert.Equal(active.Revision, (await Read()).Revision);
        for (var round = 1; round <= 2; round++)
        {
            foreach (var actor in new[] { a, b }) await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
            var next = await Read(); Assert.Equal(round == 1 ? 750m : 656m, Energy(next));
            Assert.Equal(round + 1, next.Encounters!.Single().Round);
        }
        var final = await Read();
        Assert.Single(final.Encounters!.Single().Events!, e => e.Kind == "hartowanie_upkeep");
        Assert.Single(final.Encounters!.Single().Events!, e => e.Kind == "hartowanie_activated");
        var stop = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(final, player.Id, null), CampaignAction.Combat, TargetId: a, CombatChange: new(CombatAction.DeactivateHartowanie, ActorId: a));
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
        Assert.Equal(656m, Energy(stopped));
        Assert.Equal(final.Encounters!.Single().Turn, stoppedEncounter.Turn);
        Assert.Null(stoppedEncounter.Participants.Single(p => p.Profile.CharacterId == a).Hartowanie);
        Assert.Single(stoppedEncounter.Events!, e => e.Kind == "hartowanie_ended");
        Assert.True(CombatProjection.Project(stopped, player.Id).Single().Participants.Single(p => p.CharacterId == a).HartowanieActive == false);
        Assert.DoesNotContain("hartowanie_ended", JsonSerializer.Serialize(CombatProjection.Project(stopped, other.Id)));
        foreach (var actor in new[] { a, b }) await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
        var after = await Read();
        Assert.Equal(656m, Energy(after));
        Assert.Single(after.Encounters!.Single().Events!, e => e.Kind == "hartowanie_upkeep");
    }
}
