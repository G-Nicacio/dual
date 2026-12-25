using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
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

    private static SheetState LegacyOverBudgetSheet(int level, int purchasedPoints)
    {
        var budget = SheetRules.Budget(level);
        var initial = SheetRules.Create();
        var natural = initial.Attributes.Sum(attribute => attribute.NaturalBudgetCost);
        var attributes = initial.Attributes.Select(attribute => attribute.Kind == AttributeKind.Strength
            ? attribute with { InvestedPoints = budget.Attributes - natural }
            : attribute).ToArray();
        var remaining = budget.Skills;
        var skills = initial.Skills.Select(skill =>
        {
            var points = Math.Min(10, remaining);
            remaining -= points;
            return skill with { Points = points };
        }).ToArray();
        Assert.Equal(0, remaining);
        var talents = Enumerable.Range(0, budget.Talents)
            .Select(index => new TalentAcquisition($"legacy-talent-{index}", "legacy-fixture-v1", 1)).ToArray();
        return initial with
        {
            Level = level,
            Experience = SheetRules.ExperienceToReach(level),
            Attributes = attributes,
            Skills = skills,
            Masteries = [new("bows", 4, 77, purchasedPoints)],
            Talents = talents,
            AllocationPending = true
        };
    }

    [PostgresFact]
    public async Task LegacyMasteryOverspendSurvivesPostgresReopenFinishAllocationLevelUpAndGrant()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var user = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"mastery-budget-{Guid.NewGuid():N}@dualidade.test", "Fixture orçamento", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(user.Id, Guid.NewGuid(), "Fixture orçamento N+1", default);
        var created = await service.Execute(campaign, user, new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Legado"));
        Assert.True(created.IsSuccess, created.Error);
        var character = created.Value!.CreatedId!.Value;
        async Task<CampaignState> Read(CampaignStore? source = null)
        {
            await using var tx = await (source ?? store).Begin(campaign, default);
            return tx.State;
        }
        async Task<Result<CampaignAck>> Change(SheetChange change)
        {
            var state = await Read();
            return await service.Execute(campaign, user, new(Guid.NewGuid(), state.Revision,
                CampaignAction.ChangeSheet, TargetId: character, SheetChange: change));
        }
        Assert.True((await Change(new(SheetAction.Initialize))).IsSuccess);
        var historicalPolicy = new[] { 0, 1, 2, 2, 2, 2 };
        var configuredHistoricalPolicy = await service.Execute(campaign, user, new(Guid.NewGuid(), (await Read()).Revision,
            CampaignAction.SetMasteryCosts, MasteryRankCosts: historicalPolicy, Reason: "Política histórica não unitária da fixture"));
        Assert.True(configuredHistoricalPolicy.IsSuccess, configuredHistoricalPolicy.Error);
        var beforeBlockedPurchase = await Read();
        var blockedPurchase = new CampaignCommand(Guid.NewGuid(), beforeBlockedPurchase.Revision,
            CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 1));
        Assert.Equal("mastery_cost_policy_incompatible", (await service.Execute(campaign, user, blockedPurchase)).Error);
        var afterBlockedPurchase = await Read();
        Assert.Equal(JsonSerializer.Serialize(beforeBlockedPurchase), JsonSerializer.Serialize(afterBlockedPurchase));
        Assert.Equal(historicalPolicy, afterBlockedPurchase.MasteryRankCosts);
        await using (var eventCount = db.CreateCommand("SELECT COUNT(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2"))
        {
            eventCount.Parameters.AddWithValue(campaign); eventCount.Parameters.AddWithValue(blockedPurchase.CommandId);
            Assert.Equal(0L, (long)(await eventCount.ExecuteScalarAsync())!);
        }
        await using (var receiptCount = db.CreateCommand("SELECT COUNT(*) FROM campaign_receipts WHERE campaign_id=$1 AND actor_id=$2 AND command_id=$3"))
        {
            receiptCount.Parameters.AddWithValue(campaign); receiptCount.Parameters.AddWithValue(user.Id);
            receiptCount.Parameters.AddWithValue(blockedPurchase.CommandId);
            Assert.Equal(0L, (long)(await receiptCount.ExecuteScalarAsync())!);
        }
        var legacy = LegacyOverBudgetSheet(2, 5);
        Assert.True(SheetRules.Validate(legacy).IsSuccess);
        Assert.Equal(3, SheetRules.Budget(2).Masteries);
        Assert.Equal(5, SheetRules.Spent(legacy).Masteries);
        await using (var connection = await db.OpenConnectionAsync())
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await using var read = new NpgsqlCommand("SELECT state::text FROM app_campaigns WHERE id=$1 FOR UPDATE", connection, transaction);
            read.Parameters.AddWithValue(campaign);
            var raw = (string)(await read.ExecuteScalarAsync() ?? throw new InvalidOperationException("fixture campaign missing"));
            var state = JsonSerializer.Deserialize<CampaignState>(raw)
                ?? throw new InvalidOperationException("fixture campaign state is null");
            var next = state with
            {
                Characters = state.Characters.Select(record => record.Id == character
                ? record with { Sheet = legacy } : record).ToList()
            };
            await using var update = new NpgsqlCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2", connection, transaction);
            update.Parameters.AddWithValue(JsonSerializer.Serialize(next)); update.Parameters.AddWithValue(campaign);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
            await transaction.CommitAsync();
        }

        var reopened = await Read(new CampaignStore(db));
        var reopenedSheet = reopened.Characters.Single(record => record.Id == character).Sheet!;
        Assert.Equal(historicalPolicy, reopened.MasteryRankCosts);
        Assert.Equal(5, SheetRules.Spent(reopenedSheet).Masteries);
        Assert.True(SheetRules.Validate(reopenedSheet).IsSuccess);
        var finish = new CampaignCommand(Guid.NewGuid(), reopened.Revision, CampaignAction.ChangeSheet,
            TargetId: character, SheetChange: new(SheetAction.FinishAllocation));
        var finished = await service.Execute(campaign, user, finish);
        Assert.True(finished.IsSuccess, finished.Error);
        Assert.True((await service.Execute(campaign, user, finish)).IsSuccess); // exact replay, one committed transition

        var afterFinish = await Read(new CampaignStore(db));
        var persisted = afterFinish.Characters.Single(record => record.Id == character).Sheet!;
        Assert.False(persisted.AllocationPending);
        Assert.Equal(new MasteryProgress("bows", 4, 77, 5), persisted.Masteries.Single());
        // Adoption is a separate, explicit GM campaign command. It must not rewrite a legacy ledger.
        var adopted = await service.Execute(campaign, user, new(Guid.NewGuid(), afterFinish.Revision,
            CampaignAction.SetMasteryCosts, MasteryRankCosts: [0, 1, 1, 1, 1, 1], Reason: "Adoção explícita da regra de um ponto por rank"));
        Assert.True(adopted.IsSuccess, adopted.Error);
        var afterAdoption = await Read(new CampaignStore(db));
        Assert.Equal(new[] { 0, 1, 1, 1, 1, 1 }, afterAdoption.MasteryRankCosts);
        var preservedAfterAdoption = afterAdoption.Characters.Single(record => record.Id == character).Sheet!;
        Assert.Equal(new MasteryProgress("bows", 4, 77, 5), preservedAfterAdoption.Masteries.Single());
        var denied = await service.Execute(campaign, user, new(Guid.NewGuid(), afterAdoption.Revision,
            CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.BuyMastery, MasteryId: "long-blades", Rank: 1)));
        Assert.Equal("budget_exceeded", denied.Error);

        var granted = await Change(new(SheetAction.GrantMastery, MasteryId: "long-blades", Rank: 1, Reason: "Concessão GM fixture"));
        Assert.True(granted.IsSuccess, granted.Error);
        var afterGrant = await Read(new CampaignStore(db));
        var grantedSheet = afterGrant.Characters.Single(record => record.Id == character).Sheet!;
        Assert.Equal(5, SheetRules.Spent(grantedSheet).Masteries);
        Assert.Equal(0, grantedSheet.Masteries.Single(mastery => mastery.GroupId == "long-blades").PurchasedPoints);

        var advanced = await Change(new(SheetAction.AdvanceLevel, Reason: "Marco de nível fixture"));
        Assert.True(advanced.IsSuccess, advanced.Error);
        var afterLevel = await Read(new CampaignStore(db));
        var levelSheet = afterLevel.Characters.Single(record => record.Id == character).Sheet!;
        Assert.Equal(3, levelSheet.Level);
        Assert.True(levelSheet.AllocationPending);
        Assert.Equal(4, SheetRules.Budget(3).Masteries);
        Assert.Equal(5, SheetRules.Spent(levelSheet).Masteries);
        Assert.True(SheetRules.Validate(levelSheet).IsSuccess);

        var edited = await Change(new(SheetAction.EditProfile,
            Profile: levelSheet.Profile with { Biography = "Edição não relacionada fixture" }));
        Assert.True(edited.IsSuccess, edited.Error);
        var final = await Read(new CampaignStore(db));
        var finalSheet = final.Characters.Single(record => record.Id == character).Sheet!;
        Assert.Equal("Edição não relacionada fixture", finalSheet.Profile.Biography);
        Assert.Equal(5, SheetRules.Spent(finalSheet).Masteries);

        // The archive survives a rank grant, its exact replay, a rival at the same revision and reopening the store.
        CampaignCommand Grant() => new(Guid.NewGuid(), final.Revision, CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.GrantMastery, MasteryId: "bows", Rank: 5, Reason: "Treino fixture"));
        var rivals = new[] { Grant(), Grant() };
        var raced = await Task.WhenAll(rivals.Select(command => service.Execute(campaign, user, command)));
        var winner = Assert.Single(rivals, command => raced[Array.IndexOf(rivals, command)].IsSuccess);
        Assert.True((await service.Execute(campaign, user, winner)).IsSuccess);
        var trained = await Read(new CampaignStore(db));
        Assert.Equal(final.Revision + 1, trained.Revision);
        Assert.Equal(new MasteryProgress("bows", 5, 77, 5), trained.Characters.Single(record => record.Id == character).Sheet!.Masteries.Single(m => m.GroupId == "bows"));

        // Retired integer XP and the still-closed percentage award leave no event, receipt or state change.
        Assert.Equal("mastery_experience_retired", (await Change(new(SheetAction.GrantExperience, MasteryExperience: 10, RelevantMasteries: ["bows"], Reason: "Cliente antigo"))).Error);
        Assert.Equal("mastery_learning_pending", (await Change(new(SheetAction.GrantExperience, RelevantMasteries: ["bows"], Reason: "Cliente novo"))).Error);
        Assert.Equal(JsonSerializer.Serialize(trained), JsonSerializer.Serialize(await Read(new CampaignStore(db))));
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
