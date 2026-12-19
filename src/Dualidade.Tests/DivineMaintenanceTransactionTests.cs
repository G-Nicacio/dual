using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class DivineMaintenanceTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task DivineMaintenanceChoiceIsPrivateAtomicAndResumesOnce()
    {
        const string id = "test-trwanie", mastery = "test-divine-fixture-mastery", activation = "test-trwanie-act", upkeep = "test-trwanie-upkeep";
        var pin = new DefinitionPin(id, "test-1");
        var definition = new ManifestationDefinition(id, pin.Version, "Trwanie", "", "", ManifestationCategory.Racial,
            new(EntityKind.Character), new([], MasteryId: mastery, Eligible: true, Known: true), new(ActivationKind.Active, "bonus"),
            new("self", Resolution: ResolutionKind.Automatic, Trwanie: true), new(Unit: "globalRound", Tick: "end", Termination: "encounter"), [], "Fixture",
            Verified: true, Visibility: AssetVisibility.Controller, EnergyPolicyIds: [activation], MaintenancePolicyIds: [upkeep]);
        const string hartId = "test-hartowanie", hartMastery = "test-hart-mastery", hartAct = "test-hart-act", hartUpkeep = "test-hart-upkeep";
        var hartPin = new DefinitionPin(hartId, "test-1");
        var hartDefinition = new ManifestationDefinition(hartId, hartPin.Version, "Hartowanie", "", "", ManifestationCategory.Racial,
            new(EntityKind.Character), new([], MasteryId: hartMastery, Eligible: true, Known: true), new(ActivationKind.Active, "bonus"),
            new("self", Resolution: ResolutionKind.Automatic, Hartowanie: true), new(Unit: "sustained"), [], "Fixture",
            Verified: true, Visibility: AssetVisibility.Controller, EnergyPolicyIds: [hartAct], MaintenancePolicyIds: [hartUpkeep]);
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"trwanie-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"trwanie-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var other = await accounts.Provision($"trwanie-other-{Guid.NewGuid():N}@dualidade.test", "Outro", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Manutenção divina descartável", default);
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
                Attributes: CombatEngineTests.Sheet(320).Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, actor, new(SheetAction.SetResourceSnapshot, CurrentHp: 600, CurrentEnergy: 4500, Reason: "Fixture"));
            EnergyPolicy[] policies = actor == a ? [new(activation, "Ativação", pin.Version, EnergyCategory.Conventional, 3000, KnownToController: true, Source: "Fixture", ManifestationId: id),
                new(upkeep, "Manutenção", pin.Version, EnergyCategory.Conventional, 400, KnownToController: true, SurchargeApplies: false, Maintenance: true, Source: "Fixture", ManifestationId: id),
                new(hartAct, "Ativação Hartowanie", pin.Version, EnergyCategory.Conventional, 200, KnownToController: true, Source: "Fixture", ManifestationId: hartId),
                new(hartUpkeep, "Manutenção Hartowanie", pin.Version, EnergyCategory.Conventional, 100, KnownToController: true, SurchargeApplies: false, Maintenance: true, Source: "Fixture", ManifestationId: hartId)] : [];
            await Execute(CampaignAction.Resources, actor, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 2, Policies: policies), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, RacialIdentity: new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"), Reason: "Fixture"));
        var imported = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportMasteries, MasteryCatalog: [new(mastery, "Fixture", false, Public: true), new(hartMastery, "Hartowanie fixture", false, Public: true)], Reason: "Fixture"));
        Assert.True(imported.IsSuccess, imported.Error);
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.GrantMastery, MasteryId: mastery, Rank: 5, Reason: "Fixture"));
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.GrantMastery, MasteryId: hartMastery, Rank: 5, Reason: "Fixture"));
        await Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition, hartDefinition]), Reason: "Fixture"));
        foreach (var (account, actor) in new[] { (player, a), (other, b) })
        {
            var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: account.Email));
            Assert.True(invite.IsSuccess, invite.Error);
            Assert.True((await service.Execute(campaign, account, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode))).IsSuccess);
            await Execute(CampaignAction.AssignCharacter, actor, user: account.Id);
        }
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(a) with { Trwanie = pin, Hartowanie = hartPin }, CombatEngineTests.Profile(b, CombatEngineTests.Attack(damage: 200), x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(actor => new DiceRoll(20, actor == a ? 20 : 1)).ToArray()));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.ActivateHartowanie, ActorId: a, Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: a, Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Attack, ActorId: b, TargetId: a, AttackId: "hit", Reason: "Fixture"));
        var attack = (await Read()).Encounters!.Single().Pending!;
        await Execute(CampaignAction.Combat, combat: new(CombatAction.ActivateReactiveTrwanie, ActorId: a, TrwanieWindowId: attack.Plan.Id, Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.React, ActorId: a, PhysicalRolls: [new(20, 15)], Reason: "Fixture"));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: b, Reason: "Fixture"));
        foreach (var actor in new[] { a, b }) await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var waiting = await Read(); var e = waiting.Encounters!.Single(); var decision = Assert.IsType<DivineMaintenanceDecision>(e.DivineMaintenance);
        var sheet = CombatEngineTests.Character(waiting, a);
        Assert.Equal(2, e.Round); Assert.True(e.RoundDue); Assert.Null(e.Turn); Assert.Equal(20, waiting.Timeline!.Seconds);
        Assert.Equal(500, sheet.CurrentEnergy); Assert.Equal(600, sheet.CurrentHp);
        Assert.Equal(120, Assert.Single(sheet.Resources!.Health!.Trwanie!.Impacts).Components.Sum(c => c.Amount));
        Assert.Equal(new DivineMaintenanceOffer(94, 500, true, true, false), decision.Offer);
        Assert.Equal(decision, CombatProjection.Project(waiting, player.Id).Single().DivineMaintenance);
        Assert.Null(CombatProjection.Project(waiting, other.Id).Single().DivineMaintenance);
        Assert.DoesNotContain(decision.Id, JsonSerializer.Serialize(AccessPolicy.Project(waiting, other.Id)));
        CampaignCommand Choice(CampaignState state) => new(Guid.NewGuid(), CombatProjection.Revision(state, player.Id, null), CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.ChooseDivineMaintenance, EncounterId: e.Id, ActorId: a, DivineMaintenanceId: decision.Id, DivineMaintenancePriority: DivineMaintenancePriority.Hartowanie));
        var command = Choice(waiting); var before = JsonSerializer.Serialize(waiting);
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, other, command)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, other, command)).Error);
        var preview = await service.PreviewCombat(campaign, player, command);
        Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(94, preview.Value!.EnergyCost);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        await Execute(CampaignAction.RevokeCharacter, a, user: player.Id);
        var revoked = await Read();
        Assert.Null(CombatProjection.Project(revoked, player.Id).Single().DivineMaintenance);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, command)).Error);
        await Execute(CampaignAction.AssignCharacter, a, user: player.Id);
        waiting = await Read(); command = Choice(waiting); before = JsonSerializer.Serialize(waiting);
        Assert.True((await service.PreviewCombat(campaign, player, command)).IsSuccess);
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_divine_priority_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, command));
            Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        }
        finally
        {
            await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_divine_priority_reject"); await remove.ExecuteNonQueryAsync();
        }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, command))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var resumed = await Read(); var next = resumed.Encounters!.Single(); sheet = CombatEngineTests.Character(resumed, a);
        Assert.Equal(waiting.Revision + 1, resumed.Revision); Assert.Equal(3, next.Round); Assert.Equal(a, next.Turn!.CharacterId);
        Assert.False(next.RoundDue); Assert.Null(next.DivineMaintenance); Assert.Equal(20, resumed.Timeline!.Seconds);
        Assert.Equal(406, sheet.CurrentEnergy); Assert.Equal(480, sheet.CurrentHp);
        Assert.Single(sheet.Resources!.Health!.TrwanieSettlements!); Assert.Null(sheet.Resources!.Health!.Trwanie);
        var p = next.Participants.Single(p => p.Profile.CharacterId == a);
        Assert.NotNull(p.Hartowanie); Assert.Null(p.Trwanie);
        Assert.Single(next.Events!, x => x.Kind == "hartowanie_upkeep");
        Assert.Single(next.Events!, x => x.Kind == "trwanie_ended");
        Assert.True((await service.Execute(campaign, player, command)).IsSuccess);
        Assert.Equal(resumed.Revision, (await Read()).Revision);
        var stale = command with { CommandId = Guid.NewGuid(), ExpectedRevision = CombatProjection.Revision(resumed, player.Id, null) };
        Assert.False((await service.Execute(campaign, player, stale)).IsSuccess);
        Assert.Equal(resumed.Revision, (await Read()).Revision);
    }
}
