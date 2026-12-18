using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.StrahlVariantCombatTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class StrahlVariantTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public Task MasterDeclarationPlayerDefenseReconnectRollbackAndReplay() => DeclarationFlow(false);

    [PostgresFact]
    public Task ControllerDeclarationPlayerDefenseReconnectRollbackAndReplay() => DeclarationFlow(true);

    private static async Task DeclarationFlow(bool knownToCaster)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"variant-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"variant-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var caster = await accounts.Provision($"variant-caster-{Guid.NewGuid():N}@dualidade.test", "Conjurador", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Variantes descartáveis", default);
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
            EnergyPolicy[] policies = id == a ? [.. StrahlCombatTests.Caster().Resources!.Policies!, new(Cost, "Variante fixture", "test-1", EnergyCategory.Strahl, 6500, KnownToController: true, IgnoreLimit: true, Source: "Fixture", ManifestationId: Pin.Id)] : [];
            await Execute(CampaignAction.Resources, id, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 2, VitalPaymentEligible: id == a, Policies: policies), Reason: "Fixture"));
        }
        await Execute(CampaignAction.ChangeSheet, a, new(SheetAction.RecordRacialIdentity, RacialIdentity: StrahlCombatTests.Caster().RacialIdentity, Reason: "Fixture"));
        if (knownToCaster)
            await Execute(CampaignAction.Resources, a, resource: new(ResourceAction.Health, Health: new(HealthAction.Damage, 400, Origin: "DRAIN_PRIVATE_FIXTURE"), Reason: "Fixture"));
        await Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [StrahlCombatTests.Definition, Variant(StrahlVariantKind.Lebensraubstrahl) with { Visibility = knownToCaster ? AssetVisibility.Controller : AssetVisibility.MasterOnly }]), Reason: "Fixture"));
        var invite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: player.Email));
        Assert.True(invite.IsSuccess, invite.Error);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, b, user: player.Id);
        var casterInvite = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateInvite, Email: caster.Email));
        Assert.True(casterInvite.IsSuccess, casterInvite.Error);
        Assert.True((await service.Execute(campaign, caster, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: casterInvite.Value!.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, a, user: caster.Id);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(a, StrahlCombatTests.Strahl) with { StrahlVariants = [Pin] }, CombatEngineTests.Profile(b, x: 60)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture", PhysicalRolls: new[] { a, b }.Order().Select(id => new DiceRoll(20, id == a ? 20 : 1)).ToArray()));
        var before = await Read(); var frozen = JsonSerializer.Serialize(before);
        var rawParcel = knownToCaster ? Assert.Single(before.Characters.Single(c => c.Id == a).Sheet!.Resources!.Health!.Parcels!).Id : null;
        var declaration = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.Combat, TargetId: a,
            CombatChange: new(CombatAction.DeclareStrahlVariant, Reason: "Fixture", ActorId: a, Variant: new(Pin, b, DrainParcels: rawParcel is null ? null : [rawParcel])));
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, player, declaration)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, declaration)).Error);
        var preview = await service.PreviewCombat(campaign, gm, declaration); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(8125, preview.Value!.EnergyCost); Assert.Equal(0, preview.Value.VitalCost);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var casterView = CombatProjection.Project(before, caster.Id).Single();
        Assert.DoesNotContain(AssetProjection.Project(before, player.Id, false).Definitions, d => d.Id == Pin.Id);
        var playerDeclaration = declaration with { ExpectedRevision = casterView.Revision, CombatChange = declaration.CombatChange! with { Reason = null } };
        if (knownToCaster)
        {
            Assert.Equal(Pin, Assert.Single(casterView.Profiles.Single().StrahlVariants!));
            Assert.Contains(AssetProjection.Project(before, caster.Id, false).Definitions, d => d.Id == Pin.Id);
            var option = Assert.Single(Assert.Single(casterView.DrainAllocations!).Options);
            Assert.Equal(400, option.Remaining);
            Assert.DoesNotContain(rawParcel!, JsonSerializer.Serialize(casterView));
            Assert.DoesNotContain("DRAIN_PRIVATE_FIXTURE", JsonSerializer.Serialize(casterView));
            playerDeclaration = playerDeclaration with { CombatChange = playerDeclaration.CombatChange! with { Variant = new(Pin, b, DrainParcels: [option.Id]) } };
            var playerPreview = await service.PreviewCombat(campaign, caster, playerDeclaration);
            Assert.True(playerPreview.IsSuccess, playerPreview.Error);
            Assert.Equal(preview.Value!.EnergyCost, playerPreview.Value!.EnergyCost);
            Assert.DoesNotContain("Alvos autoritativos", playerPreview.Value.Summary);
            Assert.Equal("not_found", (await service.PreviewCombat(campaign, caster, playerDeclaration with
            { CombatChange = playerDeclaration.CombatChange! with { Variant = new(Pin, Guid.NewGuid(), DrainParcels: [option.Id]) } })).Error);
            Assert.Equal("healing_allocation_required", (await service.PreviewCombat(campaign, caster, playerDeclaration with
            { CombatChange = playerDeclaration.CombatChange! with { Variant = new(Pin, b, DrainParcels: ["forged"]) } })).Error);
            Assert.Equal("forbidden", (await service.Execute(campaign, caster, playerDeclaration with
            { CombatChange = playerDeclaration.CombatChange! with { PhysicalRolls = [new(20, 20)] } })).Error);
        }
        else
        {
            Assert.Null(casterView.Profiles.Single().StrahlVariants);
            Assert.DoesNotContain(AssetProjection.Project(before, caster.Id, false).Definitions, d => d.Id == Pin.Id);
            Assert.Equal("combat_attack_unavailable", (await service.PreviewCombat(campaign, caster, playerDeclaration)).Error);
            Assert.Equal("combat_attack_unavailable", (await service.Execute(campaign, caster, playerDeclaration)).Error);
        }
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var declaringUser = knownToCaster ? caster : gm;
        var approved = knownToCaster ? playerDeclaration : declaration;
        var declarations = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, declaringUser, approved)));
        Assert.All(declarations, x => Assert.True(x.IsSuccess, x.Error));
        var planned = await Read(); var e = planned.Encounters!.Single();
        Assert.Equal(before.Revision + 1, planned.Revision); Assert.True(e.Turn!.MainAvailable);
        Assert.Equal(500000, planned.Characters.Single(c => c.Id == a).Sheet!.CurrentEnergy);
        var view = CombatProjection.Project(planned, player.Id).Single(); Assert.NotNull(view.Reaction); Assert.Null(view.Private);
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(view));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var response = new CampaignCommand(Guid.NewGuid(), view.Revision, CampaignAction.Combat, TargetId: b,
            CombatChange: new(CombatAction.React, ActorId: b, Defense: DefenseChoice.Block, VariantWindowId: view.Reaction!.Id));
        Assert.Equal("reaction_window_unavailable", (await service.PreviewCombat(campaign, player, response with { CombatChange = response.CombatChange! with { VariantWindowId = "forged" } })).Error);
        var responsePreview = await service.PreviewCombat(campaign, player, response); Assert.True(responsePreview.IsSuccess, responsePreview.Error); Assert.True(responsePreview.Value!.SpendsReaction);
        Assert.Equal(0, responsePreview.Value.EnergyCost);
        var saved = JsonSerializer.Serialize(planned);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_variant_controller_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, response)); Assert.Equal(saved, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_variant_controller_reject"); await remove.ExecuteNonQueryAsync(); }
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, response)));
        Assert.All(replies, x => Assert.True(x.IsSuccess, x.Error));
        var resolved = await Read(); e = resolved.Encounters!.Single();
        Assert.Equal(planned.Revision + 1, resolved.Revision); Assert.Null(e.Pending); Assert.False(e.Turn!.MainAvailable);
        Assert.Equal(491875, resolved.Characters.Single(c => c.Id == a).Sheet!.CurrentEnergy);
        Assert.Equal(1, e.Participants.Single(p => p.Profile.CharacterId == b).ReactionsUsed);
        Assert.Equal(1, e.Events!.Count(x => x.Kind == "attack"));
        Assert.Single(e.Events!, x => x.Kind == "strahl_energy_committed");
        Assert.True((await service.Execute(campaign, declaringUser, approved)).IsSuccess);
        await Execute(CampaignAction.RevokeCharacter, a, user: caster.Id);
        Assert.False((await service.Execute(campaign, caster, playerDeclaration)).IsSuccess);
        await Execute(CampaignAction.RevokeCharacter, b, user: player.Id);
        Assert.False((await service.Execute(campaign, player, response)).IsSuccess);
    }
}
