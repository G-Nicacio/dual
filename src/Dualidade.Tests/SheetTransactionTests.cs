using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class SheetTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }
    [PostgresFact]
    public async Task PreviewRevisionIdempotencyAtomicityAndSheetEventVersion()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var user = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"sheet-{Guid.NewGuid():N}@dualidade.test", "Ficha sintética", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(user.Id, Guid.NewGuid(), "Fixture transacional", default);
        var create = await service.Execute(campaign, user, new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture"));
        var character = create.Value!.CreatedId!.Value;
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        CampaignCommand Command(long revision, SheetChange change) => new(Guid.NewGuid(), revision, CampaignAction.ChangeSheet, TargetId: character, SheetChange: change);
        var initial = Command(1, new(SheetAction.Initialize));
        var obsoleteInitialization = initial with { SheetChange = new(SheetAction.Initialize, LevelExperience: 1000) };
        Assert.Equal("general_experience_retired", (await service.PreviewSheet(campaign, user, obsoleteInitialization)).Error);
        Assert.Equal("general_experience_retired", (await service.Execute(campaign, user, obsoleteInitialization)).Error);
        Assert.Equal(1, (await Read()).Revision);
        Assert.True((await service.PreviewSheet(campaign, user, initial)).IsSuccess);
        Assert.Null((await Read()).Characters.Single().Sheet); Assert.Equal(1, (await Read()).Revision);
        Assert.True((await service.Execute(campaign, user, initial)).IsSuccess);
        Assert.True((await service.Execute(campaign, user, Command(2, new(SheetAction.SetResourceSnapshot, CurrentHp: 23, CurrentEnergy: 17, Reason: "Fixture parcial")))).IsSuccess);
        var xp = Command(3, new(SheetAction.AdvanceLevel, Reason: "Fixture XP"));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, user, xp)));
        Assert.All(attempts, a => Assert.True(a.IsSuccess));
        var state = await Read(); var sheet = state.Characters.Single().Sheet!;
        Assert.Equal(4, state.Revision); Assert.Equal(2, sheet.Level); Assert.Equal(0, sheet.Experience);
        Assert.Equal(23, sheet.CurrentHp); Assert.Equal(17, sheet.CurrentEnergy);
        var frozen = JsonSerializer.Serialize(state);
        Assert.Equal("stale_revision", (await service.Execute(campaign, user, xp with { CommandId = Guid.NewGuid() })).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_sheet_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, user, Command(4, new(SheetAction.AdvanceLevel, Reason: "Falha injetada"))));
            Assert.Equal(frozen, JsonSerializer.Serialize(await Read()));
        }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_sheet_reject"); await remove.ExecuteNonQueryAsync(); }
        await using var version = db.CreateCommand("SELECT rule_version FROM campaign_events WHERE campaign_id=$1 AND command_id=$2");
        version.Parameters.AddWithValue(campaign); version.Parameters.AddWithValue(xp.CommandId);
        Assert.Equal(Dualidade.Rules.SheetRules.Version, await version.ExecuteScalarAsync());
    }

    [PostgresFact]
    public async Task VoxLearningPreviewReplayAndPersistenceAreAtomic()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var user = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"vox-{Guid.NewGuid():N}@dualidade.test", "Fixture Vox", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(user.Id, Guid.NewGuid(), "Fixture Vox", default);
        var create = await service.Execute(campaign, user, new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture"));
        var character = create.Value!.CreatedId!.Value;
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        CampaignCommand Command(long revision, SheetChange change) => new(Guid.NewGuid(), revision, CampaignAction.ChangeSheet, TargetId: character, SheetChange: change);
        Assert.True((await service.Execute(campaign, user, Command(1, new(SheetAction.Initialize)))).IsSuccess);
        var d = VoxLearningTests.Definition();
        var imported = await service.Execute(campaign, user, new(Guid.NewGuid(), 2, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [d]))));
        Assert.True(imported.IsSuccess, imported.Error);
        var initial = Command(3, new(SheetAction.InitializeVoxKnowledge, Reason: "Registro confirmado"));
        Assert.True((await service.Execute(campaign, user, initial)).IsSuccess);
        var learn = Command(4, new(SheetAction.LearnVox, Reason: "Estudo confirmado", VoxDefinition: new(d.Id, d.Version)));
        var before = JsonSerializer.Serialize(await Read());
        var preview = await service.PreviewSheet(campaign, user, learn);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Single(preview.Value!.Vox!.Learned);
        Assert.Equal(before, JsonSerializer.Serialize(await Read()));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => service.Execute(campaign, user, learn)));
        Assert.All(attempts, r => Assert.True(r.IsSuccess, r.Error));
        var persisted = await Read();
        Assert.Equal(5, persisted.Revision);
        Assert.Equal(new DefinitionPin(d.Id, d.Version), Assert.Single(persisted.Characters.Single().Sheet!.VoxKnowledge!.Learned));
        Assert.Equal("vox_already_registered", (await service.Execute(campaign, user, learn with { CommandId = Guid.NewGuid(), ExpectedRevision = 5 })).Error);
        Assert.Equal(JsonSerializer.Serialize(persisted), JsonSerializer.Serialize(await Read()));
    }

    [PostgresFact]
    public async Task VoxOriginalPreviewAndReplayPreserveAuthorshipAndConventionalSlots()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var user = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"vox0-{Guid.NewGuid():N}@dualidade.test", "Fixture Vox original", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(user.Id, Guid.NewGuid(), "Fixture Vox original", default);
        var created = await service.Execute(campaign, user, new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture"));
        var character = created.Value!.CreatedId!.Value;
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task Change(SheetChange change)
        {
            var result = await service.Execute(campaign, user, new(Guid.NewGuid(), (await Read()).Revision,
                CampaignAction.ChangeSheet, TargetId: character, SheetChange: change));
            Assert.True(result.IsSuccess, result.Error);
        }
        await Change(new(SheetAction.Initialize));
        await Change(new(SheetAction.Configure, Secrets: new(Access: new(OtherSupernatural: true, FirstEcho: true)), Reason: "Fixture ápice"));
        for (var i = 1; i < 10; i++) await Change(new(SheetAction.AdvanceLevel, Reason: "Fixture nível"));
        var sheet = (await Read()).Characters.Single().Sheet!;
        await Change(new(SheetAction.Configure, Secrets: sheet.Secrets, Reason: "Fixture INT",
            Attributes: sheet.Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = 1000, NaturalBudgetCost = 1000 } : a).ToArray()));
        await Change(new(SheetAction.GrantMastery, MasteryId: "vox", Rank: 5, Reason: "Fixture maestria"));
        await Change(new(SheetAction.RecordRacialIdentity, Reason: "Fixture origem", RacialIdentity: new(RacialOrigin.Human, RacialEnergyNature.Human, null, "Fixture")));
        await Change(new(SheetAction.InitializeVoxKnowledge, Reason: "Fixture conhecimento"));
        var d = VoxLearningTests.Definition("original") with
        {
            Category = ManifestationCategory.VoxZero,
            VoxGrade = null,
            VoxOriginalCreatorId = character,
            Visibility = AssetVisibility.MasterOnly,
            Access = new([], MasteryId: "original-mastery")
        };
        var imported = await service.Execute(campaign, user, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Reason: "Fixture catálogo", Catalog: new(Manifestations: [d]))));
        Assert.True(imported.IsSuccess, imported.Error);
        var before = await Read();
        var register = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.RegisterVoxOriginal, Reason: "Fixture pesquisa", VoxDefinition: new(d.Id, d.Version)));
        var preview = await service.PreviewSheet(campaign, user, register);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(character, preview.Value!.Vox!.Original!.CreatorId);
        Assert.Equal(28, preview.Value!.Vox!.Slots);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await Read()));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => service.Execute(campaign, user, register)));
        Assert.All(attempts, r => Assert.True(r.IsSuccess, r.Error));
        var persisted = await Read();
        Assert.Equal(before.Revision + 1, persisted.Revision);
        Assert.Equal(before.Characters.Single().Revision, persisted.Characters.Single().Revision);
        Assert.Equal(character, persisted.Characters.Single().Sheet!.VoxKnowledge!.Original!.CreatorId);
        Assert.Empty(persisted.Characters.Single().Sheet!.VoxKnowledge!.Learned);
        Assert.Equal("vox_original_already_registered", (await service.Execute(campaign, user, register with { CommandId = Guid.NewGuid(), ExpectedRevision = persisted.Revision })).Error);
    }

}
