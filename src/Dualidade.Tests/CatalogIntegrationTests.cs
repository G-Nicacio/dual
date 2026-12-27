using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class CatalogIntegrationTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [Fact]
    public void InventoryRequiresStoredInheritanceToMatchResolvedDefinition()
    {
        var parent = new ManifestationDefinition("parent", "fixture-1", "Parent", "", "", ManifestationCategory.Special,
            new(EntityKind.Character), new([]), new(ActivationKind.Active), new(RangeMetres: 5), new(), [], "fixture");
        var child = parent with { Id = "child", InheritsId = parent.Id, InheritsVersion = parent.Version, Targeting = new(RangeMetres: 9) };
        var raw = new AssetCatalog(Manifestations: [parent, child]);
        var imported = AssetCatalogRules.Import(new(), raw);
        Assert.True(imported.IsSuccess, imported.Error);
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [], Assets: new(Catalog: raw));
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("invalid_asset_catalog", CatalogGateRules.Inspect(state).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        var normalized = state with { Assets = new(Catalog: imported.Value!) };
        var inventory = CatalogEvidenceRules.Inspect(normalized, []);
        Assert.True(inventory.IsSuccess, inventory.Error);
        Assert.Equal(2, inventory.Value!.Count(r => r.Entry.Key.Kind == CatalogDefinitionKind.Manifestation));
        Assert.All(inventory.Value!, r => Assert.False(r.HasAutomationEvidence || r.HasGenerationEvidence));
        var explicitOverride = state with { Assets = new(Catalog: new(Manifestations: [parent, child with { ExplicitOverrides = ["targeting"] }])) };
        Assert.True(CatalogGateRules.Inspect(explicitOverride).IsSuccess);
    }

    [PostgresFact]
    public async Task DraftImportEvidenceProjectionAndAcquisitionRemainSeparateAcrossTransactions()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User() => await accounts.Provision($"catalog-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var gm = await User(); var player = await User();
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Catalog fixture", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Gm(CampaignCommand command)
        {
            var result = await service.Execute(campaign, gm, command with { ExpectedRevision = (await Read()).Revision });
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var invite = await Gm(new(Guid.NewGuid(), 0, CampaignAction.CreateInvite, Email: player.Email));
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var character = (await Gm(new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture"))).CreatedId!.Value;
        await Gm(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.Initialize)));
        await Gm(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.Configure, Secrets: new(Access: new(OtherSupernatural: true)), Reason: "Fixture")));
        await Gm(new(Guid.NewGuid(), 0, CampaignAction.AssignCharacter, TargetId: character, UserId: player.Id));
        var legacy = new TalentDefinition("fixture-legacy", "Fixture legacy", "fixture", 1, 1, [], "Fixture", "fixture", "test-1", true, true);
        var draft = legacy with
        {
            Id = "fixture-reserved",
            Public = false,
            Verified = false,
            TypedPrerequisites = [new(TalentRequirementKind.CharacterClass, "RESERVED_FIXTURE", "fixture", CharacterClass.Supernatural)]
        };
        var import = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ImportTalents, TalentCatalog: [legacy, draft], Reason: "Fixture import");
        var stream = new ProjectionStream("fixture-catalog");
        Assert.NotNull(stream.Next(AccessPolicy.Project(await Read(), player.Id)!));
        Assert.Equal("forbidden", (await service.Execute(campaign, player, import)).Error);
        Assert.True((await service.Execute(campaign, gm, import)).IsSuccess);
        Assert.True((await service.Execute(campaign, gm, import)).IsSuccess);
        var stored = await Read();
        Assert.Equal(import.ExpectedRevision + 1, stored.Revision);
        Assert.Equal(draft.TypedPrerequisites!, stored.TalentCatalog!.Single(t => t.Id == draft.Id).TypedPrerequisites!);
        var packet = stream.Next(AccessPolicy.Project(stored, player.Id)!)!;
        Assert.DoesNotContain("RESERVED_FIXTURE", JsonSerializer.Serialize(packet));
        Assert.Equal(legacy.Id, Assert.Single(AccessPolicy.Project(stored, player.Id)!.TalentCatalog!).Id);
        Assert.Contains("RESERVED_FIXTURE", JsonSerializer.Serialize(AccessPolicy.Project(stored, gm.Id)));
        var report = CatalogEvidenceRules.InspectRequirements(stored, character, []);
        Assert.True(report.IsSuccess, report.Error);
        Assert.Equal(TalentRequirementState.Satisfied, Assert.Single(report.Value!.Requirements).State);
        var key = Assert.Single(report.Value.Requirements).Talent;
        var evidence = new CatalogGateEvidence(key, CatalogGate.RecoveredSource, CatalogGateState.Confirmed, "fixture source");
        var gateReport = CatalogEvidenceRules.Inspect(stored, [evidence]);
        Assert.True(gateReport.IsSuccess, gateReport.Error);
        Assert.All(gateReport.Value!, r => Assert.False(r.HasAutomationEvidence || r.HasGenerationEvidence));
        var frozen = JsonSerializer.Serialize(stored);
        CampaignCommand Acquire(UserIdentity user, string talent) => new(Guid.NewGuid(), user.Id == gm.Id ? stored.Revision : stored.Characters.Single().Revision,
            CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.AcquireTalent, TalentId: talent));
        foreach (var actor in new[] { gm, player })
        {
            var denied = Acquire(actor, draft.Id);
            Assert.Equal("talent_unavailable", (await service.PreviewSheet(campaign, actor, denied)).Error);
            Assert.Equal("talent_unavailable", (await service.Execute(campaign, actor, denied)).Error);
            await using var tx = await store.Begin(campaign, default);
            Assert.Null(await tx.FindReceipt(actor.Id, denied.CommandId, default));
        }
        var publish = import with
        {
            CommandId = Guid.NewGuid(),
            ExpectedRevision = stored.Revision,
            TalentCatalog = [legacy, draft with
        {
            Public = true, Verified = true,
            // Classe sozinha pode ser publicada; a capacidade é que mantém o rascunho reservado.
            TypedPrerequisites = [new(TalentRequirementKind.LearnedCapability, "RESERVED_FIXTURE", "fixture", CapabilityName: "fixture")]
        }]
        };
        Assert.Equal("invalid_catalog", (await service.Execute(campaign, gm, publish)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        var acquire = Acquire(player, legacy.Id);
        Assert.True((await service.PreviewSheet(campaign, player, acquire)).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        Assert.True((await service.Execute(campaign, player, acquire)).IsSuccess);
        Assert.True((await service.Execute(campaign, player, acquire)).IsSuccess);
        Assert.Equal(legacy.Id, Assert.Single((await Read()).Characters.Single().Sheet!.Talents).DefinitionId);
        await Gm(import with { CommandId = Guid.NewGuid(), TalentCatalog = [legacy, draft with { Description = "Revised draft" }] });
        var revised = await Read();
        var result = CatalogEvidenceRules.Inspect(revised, [evidence]);
        Assert.True(result.IsSuccess, result.Error);
        var updated = result.Value!.Single(r => r.Entry.Key.Kind == CatalogDefinitionKind.Talent && r.Entry.Key.Id == draft.Id);
        Assert.NotEqual(key.Fingerprint, updated.Entry.Key.Fingerprint);
        Assert.Equal(CatalogGateState.Unknown, updated.Gates[CatalogGate.RecoveredSource]);
        Assert.False(updated.HasAutomationEvidence || updated.HasGenerationEvidence);
        var reconnect = new ProjectionStream("fixture-reconnect").Next(AccessPolicy.Project(revised, player.Id)!)!;
        Assert.True(reconnect.Reset);
        Assert.DoesNotContain("RESERVED_FIXTURE", JsonSerializer.Serialize(reconnect));
        Assert.DoesNotContain(draft.Id, JsonSerializer.Serialize(reconnect));
    }
}
