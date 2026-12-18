using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.StrahlSalvoCombatTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class StrahlSalvoControllerTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task ControllerDeclarationPlayerDefenseReconnectRollbackAndReplay()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"salvo-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"salvo-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var caster = await accounts.Provision($"salvo-caster-{Guid.NewGuid():N}@dualidade.test", "Conjurador", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Salvas descartáveis", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null,
            AssetChange? asset = null, CombatChange? combat = null, Guid? user = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action, Name: "Fixture", TargetId: target,
                CampaignVisible: action == CampaignAction.CreateCharacter ? true : null, SheetChange: sheet, ResourceChange: resource, AssetChange: asset, CombatChange: combat, UserId: user));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var id in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.Configure, Secrets: new(EnergyStock: 10000000), Attributes: StrahlCombatTests.Caster().Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, id, new(SheetAction.SetResourceSnapshot, CurrentHp: 1000, CurrentEnergy: id == a ? 500000 : 4000, Reason: "Fixture"));
            EnergyPolicy[] policies = id == a ? [.. StrahlCombatTests.Caster().Resources!.Policies!, new(Cost, "Salva fixture", "test-1", EnergyCategory.Strahl, 5000, KnownToController: true, IgnoreLimit: true, Source: "Fixture", ManifestationId: Pin.Id)] : [];
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 2, VitalPaymentEligible: id == a, Policies: policies), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, RacialIdentity: StrahlCombatTests.Caster().RacialIdentity, Reason: "Fixture"));
        await Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [StrahlCombatTests.Definition, Variant(StrahlSalvoKind.Salvenstrahl) with { Visibility = AssetVisibility.Controller }]), Reason: "Fixture"));
        var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: player.Email));
        Assert.True(invite.IsSuccess, invite.Error);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, b, user: player.Id);
        var casterInvite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: caster.Email));
        Assert.True(casterInvite.IsSuccess, casterInvite.Error);
        Assert.True((await service.Execute(campaign, caster, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: casterInvite.Value!.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, a, user: caster.Id);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(a, StrahlCombatTests.Strahl) with { StrahlSalvos = [Pin] }, CombatEngineTests.Profile(b, x: 60)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray()));
        var before = await Read(); var frozen = JsonSerializer.Serialize(before);
        var declaration = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.DeclareStrahlSalvo, Reason: "Fixture", ActorId: a, Salvo: new(Pin, [b, b])));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, player, declaration)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, declaration)).Error);
        var preview = await service.PreviewCombat(campaign, gm, declaration); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(15625, preview.Value!.EnergyCost); Assert.Equal(0, preview.Value.VitalCost);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var casterView = CombatProjection.Project(before, caster.Id).Single();
        Assert.Equal(Pin, Assert.Single(casterView.Profiles.Single().StrahlSalvos!));
        Assert.Contains(AssetProjection.Project(before, caster.Id, false).Definitions, d => d.Id == Pin.Id);
        Assert.DoesNotContain(AssetProjection.Project(before, player.Id, false).Definitions, d => d.Id == Pin.Id);
        var playerDeclaration = declaration with { ExpectedRevision = casterView.Revision, CombatChange = declaration.CombatChange! with { Reason = null } };
        var playerPreview = await service.PreviewCombat(campaign, caster, playerDeclaration);
        Assert.True(playerPreview.IsSuccess, playerPreview.Error);
        Assert.Equal(preview.Value!.EnergyCost, playerPreview.Value!.EnergyCost);
        Assert.Equal("not_found", (await service.PreviewCombat(campaign, caster, playerDeclaration with
        { CombatChange = playerDeclaration.CombatChange! with { Salvo = new(Pin, [Guid.NewGuid()]) } })).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, caster, playerDeclaration with
        { CombatChange = playerDeclaration.CombatChange! with { PhysicalRolls = [new(20, 20)] } })).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var declarations = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, caster, playerDeclaration)));
        Assert.All(declarations, x => Assert.True(x.IsSuccess, x.Error));
        var planned = await Read(); var e = planned.Encounters!.Single();
        Assert.Equal(before.Revision + 1, planned.Revision); Assert.True(e.Turn!.MainAvailable);
        Assert.Equal(500000, planned.Characters.Single(c => c.Id == a).Sheet!.CurrentEnergy);
        var view = CombatProjection.Project(planned, player.Id).Single(); Assert.NotNull(view.Reaction); Assert.Null(view.Private);
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(view));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var response = new CampaignCommand(Guid.NewGuid(), view.Revision, CampaignAction.Combat, TargetId: b,
            CombatChange: new(CombatAction.React, ActorId: b, Defense: DefenseChoice.Block, SalvoWindowId: view.Reaction!.Id));
        Assert.Equal("reaction_window_unavailable", (await service.PreviewCombat(campaign, player, response with { CombatChange = response.CombatChange! with { SalvoWindowId = "forged" } })).Error);
        var responsePreview = await service.PreviewCombat(campaign, player, response); Assert.True(responsePreview.IsSuccess, responsePreview.Error); Assert.True(responsePreview.Value!.SpendsReaction);
        Assert.Equal(0, responsePreview.Value.EnergyCost);
        var saved = JsonSerializer.Serialize(planned);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_salvo_controller_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, response)); Assert.Equal(saved, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_salvo_controller_reject"); await remove.ExecuteNonQueryAsync(); }
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, response)));
        Assert.All(replies, x => Assert.True(x.IsSuccess, x.Error));
        var resolved = await Read(); e = resolved.Encounters!.Single();
        Assert.Equal(planned.Revision + 1, resolved.Revision); Assert.Null(e.Pending); Assert.False(e.Turn!.MainAvailable);
        Assert.Equal(484375, resolved.Characters.Single(c => c.Id == a).Sheet!.CurrentEnergy);
        Assert.Equal(1, e.Participants.Single(p => p.Profile.CharacterId == b).ReactionsUsed);
        Assert.Equal(2, e.Events!.Count(x => x.Kind == "attack"));
        Assert.Single(e.Events!, x => x.Kind == "strahl_energy_committed");
        Assert.True((await service.Execute(campaign, caster, playerDeclaration)).IsSuccess);
        await Execute(CampaignAction.RevokeCharacter, a, user: caster.Id);
        Assert.False((await service.Execute(campaign, caster, playerDeclaration)).IsSuccess);
        await Execute(CampaignAction.RevokeCharacter, b, user: player.Id);
        Assert.False((await service.Execute(campaign, player, response)).IsSuccess);
    }
}
