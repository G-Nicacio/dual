using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class L11CatalogImportTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    private static ItemModel Model(string version = "v1") => new("synthetic-l11", version, "Fixture L11", ItemKind.Weapon, "Fixture sintética", true);
    private static CampaignState State() => new(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [], Assets: new(Catalog: new(Items: [Model() with { MaximumIntegrity = 100 }])));

    [Fact]
    public void R006_IntegratedLedgerCannotHealSolarDebtWithRegenerationBudget500()
    {
        var sheet = RegenerationTests.Wounded(5, 400);
        sheet = sheet with
        {
            Resources = sheet.Resources! with
            {
                Health = sheet.Resources.Health! with
                {
                    Parcels =
            [new("conventional", HealthParcelKind.Conventional, "Fixture", 400, 400, 0, 0, Recovery: RecoveryOrigin.Conventional),
             new("solar", HealthParcelKind.Solar, "Fixture", 200, 200, HealingRestriction.NoRegeneration, 0)]
                }
            }
        };
        var healed = HealthRules.Apply(sheet, new(HealthAction.Heal, 500, Method: HealingMethod.Regeneration, ParcelIds: ["conventional"]), "fixture", 0);
        Assert.True(healed.IsSuccess, healed.Error);
        Assert.Equal(800, healed.Value!.CurrentHp);
        Assert.Equal(200, healed.Value.Resources!.Health!.Parcels!.Single(p => p.Id == "solar").Remaining);
        Assert.Equal("healing_restricted", HealthRules.Apply(sheet, new(HealthAction.Heal, 500, Method: HealingMethod.Regeneration,
            ParcelIds: ["conventional", "solar"]), "fixture", 0).Error);
    }

    [Fact]
    public void DryRunDistinguishesNewRevisionIdenticalConflictAndDuplicatesWithoutMutation()
    {
        var state = State(); var before = JsonSerializer.Serialize(state);
        var report = CatalogImportReports.Inspect(state, new(Items: [Model(), Model("v2"), Model() with { Id = "new" }]));
        Assert.True(report.CanImport, report.Error);
        Assert.Equal(new[] { "identical", "new_revision", "new_record" }, report.Records.Select(r => r.Change));
        Assert.All(report.Records, r => { Assert.Equal(8, r.Gates.Count); Assert.Equal(CatalogGateState.Blocked, r.Gates[CatalogGate.AutomaticUse]); });
        var conflict = CatalogImportReports.Inspect(state, new(Items: [Model() with { Name = "changed" }]));
        Assert.False(conflict.CanImport); Assert.Equal("revision_conflict", Assert.Single(conflict.Records).Change);
        var duplicate = CatalogImportReports.Inspect(state, new(Items: [Model("v2"), Model("v2")]));
        Assert.False(duplicate.CanImport); Assert.All(duplicate.Records, r => Assert.Equal("duplicate", r.Change));
        var invalidSibling = CatalogImportReports.Inspect(state, new(Items: [Model(), Model("v2") with { Kind = (ItemKind)999 }]));
        Assert.False(invalidSibling.CanImport);
        Assert.Equal("identical", invalidSibling.Records[0].Change);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void MissingManifestationShapeIsRejectedInsteadOfThrowing()
    {
        var definition = new ManifestationDefinition("synthetic", "v1", "Fixture", "", "", ManifestationCategory.Special,
            new(EntityKind.Character), new([]), new(ActivationKind.Active), null!, new(), [], "Fixture");
        Assert.Equal("invalid_asset_catalog", AssetCatalogRules.Import(new(), new(Manifestations: [definition])).Error);
        Assert.False(CatalogImportReports.Inspect(State(), new(Manifestations: [definition])).CanImport);
    }

    [PostgresFact]
    public async Task TalentDryRunPreservesAcquisitionAndRefusesIncompatibleEdition()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"l11-talents-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture L11 talentos", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignCommand command)
        {
            var result = await service.Execute(campaign, gm, command with { ExpectedRevision = (await Read()).Revision });
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var talent = new TalentDefinition("synthetic-talent", "Fixture", "fixture", 1, 1, [], "Fixture", "Fixture sintética", "v1", true, true);
        var input = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportTalents, TalentCatalog: [talent], Reason: "Fixture");
        var before = JsonSerializer.Serialize(await Read());
        var preview = await service.PreviewCatalogImport(campaign, gm, input);
        Assert.True(preview.IsSuccess); Assert.True(preview.Value!.CanImport);
        Assert.Equal("new_record", Assert.Single(preview.Value.Records).Change);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        await Execute(input);
        var character = (await Execute(new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture"))).CreatedId!.Value;
        await Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.Initialize)));
        await Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.AcquireTalent, TalentId: talent.Id)));
        var pinned = await Read();
        var replacement = input with { CommandId = Guid.NewGuid(), ExpectedRevision = pinned.Revision, TalentCatalog = [talent with { Version = "v2" }] };
        var denied = await service.PreviewCatalogImport(campaign, gm, replacement);
        Assert.True(denied.IsSuccess); Assert.True(denied.Value!.CanImport);
        Assert.True((await service.Execute(campaign, gm, replacement)).IsSuccess);
        var revised = await Read();
        Assert.Contains(revised.TalentRevisionHistory!, t => t.Id == talent.Id && t.Version == "v1");
        var tampered = replacement with
        {
            CommandId = Guid.NewGuid(),
            ExpectedRevision = revised.Revision,
            TalentCatalog = [talent with { Description = "Changed old revision" }]
        };
        Assert.Equal("catalog_revision_conflict", (await service.Execute(campaign, gm, tampered)).Error);
        Assert.Equal("v1", Assert.Single((await Read()).Characters.Single().Sheet!.Talents).Version);
    }

    [PostgresFact]
    public async Task DryRunAndConfirmationRevalidateAuthorityRevisionConcurrencyAndOutbox()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"l11-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var stranger = await accounts.Provision($"l11-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture L11", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var command = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [Model()]), Reason: "Fixture sintética"));
        var before = JsonSerializer.Serialize(await Read());
        Assert.Equal("not_found", (await service.PreviewCatalogImport(campaign, stranger, command)).Error);
        var preview = await service.PreviewCatalogImport(campaign, gm, command);
        Assert.True(preview.IsSuccess); Assert.True(preview.Value!.CanImport);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_l11_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, command));
            Assert.Equal(before, JsonSerializer.Serialize(await Read()));
            await using var tx = await store.Begin(campaign, default);
            Assert.Null(await tx.FindReceipt(gm.Id, command.CommandId, default));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_l11_reject"); await remove.ExecuteNonQueryAsync(); }
        var repeated = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, gm, command)));
        Assert.All(repeated, r => Assert.True(r.IsSuccess, r.Error));
        Assert.Equal(command.ExpectedRevision + 1, (await Read()).Revision);
        Assert.Equal("stale_revision", (await service.PreviewCatalogImport(campaign, gm, command)).Error);
        Assert.Equal("stale_revision", (await service.Execute(campaign, gm, command with { CommandId = Guid.NewGuid() })).Error);
        var v2 = command with
        {
            CommandId = Guid.NewGuid(),
            ExpectedRevision = (await Read()).Revision,
            AssetChange = command.AssetChange! with { Catalog = new(Items: [Model("v2")]) }
        };
        Assert.True((await service.Execute(campaign, gm, v2)).IsSuccess);
        Assert.Equal(2, (await Read()).Assets!.Catalog!.Items!.Length);
        // Retirada do papel após prévia: recibos e confirmação revalidam autoridade atual.
        var pending = v2 with { CommandId = Guid.NewGuid(), ExpectedRevision = (await Read()).Revision };
        Assert.True((await service.PreviewCatalogImport(campaign, gm, pending)).IsSuccess);
        await using (var revoke = db.CreateCommand("UPDATE app_campaigns SET state=jsonb_set(state,'{Members}','[]'::jsonb) WHERE id=$1"))
        { revoke.Parameters.AddWithValue(campaign); await revoke.ExecuteNonQueryAsync(); }
        Assert.Equal("not_found", (await service.PreviewCatalogImport(campaign, gm, pending)).Error);
        Assert.Equal("not_found", (await service.Execute(campaign, gm, pending)).Error);
        Assert.Equal("not_found", (await service.Execute(campaign, gm, command)).Error);
    }
}
