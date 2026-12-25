using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class TableTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string c) => c; public string Unprotect(string c) => c; }
    [PostgresFact]
    public async Task M006_CorrectionPreviewDependenciesConcurrencyReplayAndPermissionBarrierAreTransactional()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User() => await accounts.Provision($"table-{Guid.NewGuid():N}@dualidade.test", "Participante sintético", "fixture_password_only_42!");
        var gm = await User(); var player = await User(); var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "Fixture mesa", default);
        var fixture = ArenaExecutionTests.SetupArena() with { Id = id, Members = [new(gm.Id, CampaignRole.GameMaster, "Mestre"), new(player.Id, CampaignRole.Player, "Jogador")], Access = [new(A, player.Id, true)] };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2")) { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(id); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        async Task<CampaignCommand> Arena(ArenaChange change)
        {
            var s = await Read(); var c = new CampaignCommand(Guid.NewGuid(), ArenaProjection.Revision(s, player.Id), CampaignAction.Arena, TargetId: A, ArenaChange: change);
            var p = await service.PreviewArena(id, player, c); Assert.True(p.IsSuccess, p.Error);
            return c with { ArenaChange = change with { PlanFingerprint = p.Value!.Plan!.Fingerprint } };
        }
        async Task<CampaignCommand> Table(TableChange change)
        {
            var c = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: change);
            var before = JsonSerializer.Serialize(await Read()); var p = await service.PreviewTable(id, gm, c); Assert.True(p.IsSuccess, p.Error); Assert.Equal(before, JsonSerializer.Serialize(await Read()));
            return c with { TableChange = change with { Approval = p.Value!.Approval } };
        }
        var move = await Arena(new(ArenaAction.Move, ActorId: A, Destination: new(2, 5))); Assert.True((await service.Execute(id, player, move)).IsSuccess);
        var attack = await Arena(new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit")); Assert.True((await service.Execute(id, player, attack)).IsSuccess);
        var pause = await Table(new(TableAction.Pause, "Pausa de fixture")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        Assert.True((await service.Execute(id, player, move)).IsSuccess); // Recibo de ação já aplicada não repete gasto durante pausa.
        Assert.Equal("pause_at_safe_boundary", (await service.PreviewTable(id, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: new(TableAction.Correct, "Fixture", CheckpointRevision: 0)))).Error);
        var resume = await Table(new(TableAction.Resume, "Retomada de fixture")); Assert.True((await service.Execute(id, gm, resume)).IsSuccess);
        var react = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Combat, CombatChange: new(CombatAction.React, ActorId: B, Reason: "Dado físico autorizado", PhysicalRolls: [new(20, 12)]));
        Assert.True((await service.Execute(id, gm, react)).IsSuccess); Assert.Equal(30, Character(await Read(), B).CurrentHp);
        pause = await Table(new(TableAction.Pause, "Correção aprovada em fixture")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var correct = await Table(new(TableAction.Correct, "Restaurar movimento e ataque de fixture", CheckpointRevision: 0));
        Assert.Equal("forbidden", (await service.PreviewTable(id, player, correct)).Error); Assert.Equal("forbidden", (await service.TableCheckpoints(id, player)).Error);
        var preview = await service.PreviewTable(id, gm, correct); Assert.Contains(preview.Value!.DependentActions, d => d.Contains("Jogador"));
        var beforeCorrect = await Read(); Assert.Equal("table_preview_required", (await service.Execute(id, gm, correct with { CommandId = Guid.NewGuid(), TableChange = correct.TableChange! with { Approval = "forjado" } })).Error);
        Assert.Equal(JsonSerializer.Serialize(beforeCorrect), JsonSerializer.Serialize(await Read()));
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.Execute(id, gm, correct))); Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        var after = await Read(); Assert.Equal(beforeCorrect.Revision + 1, after.Revision); Assert.Single(after.Table!.Corrections!);
        Assert.Contains(move.CommandId, after.Table.Corrections![0].InvalidatedCommands); Assert.Contains(react.CommandId, after.Table.Corrections![0].InvalidatedCommands);
        Assert.Contains(CombatProjection.Project(after, player.Id).Single().Events, e => e.Corrected);
        Assert.Equal(70, Character(after, B).CurrentHp); Assert.Equal(0, Encounter(after).Turn!.MovementSpent); Assert.True(Encounter(after).Turn!.MainAvailable);
        Assert.Equal(Encounter(beforeCorrect).RandomCursor, Encounter(after).RandomCursor); Assert.True(CombatProjection.Revision(after, player.Id, Encounter(after).Id) > CombatProjection.Revision(beforeCorrect, player.Id, Encounter(beforeCorrect).Id));
        resume = await Table(new(TableAction.Resume, "Preparar teste da revisão conhecida")); Assert.True((await service.Execute(id, gm, resume)).IsSuccess);
        var staleAttack = await Arena(new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"));
        pause = await Table(new(TableAction.Pause, "Migrar revisão conhecida")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var beforeMigration = await Read(); var profiles = Encounter(beforeMigration).Participants.Select(p => p.Profile.CharacterId == A ? p.Profile with { Attacks = [Attack() with { Version = "fixture-2", FixedDamage = [new(DamageType.Physical, 5)] }] } : p.Profile).ToArray();
        var migration = await Table(new(TableAction.MigrateEncounter, "Nova revisão explícita", EncounterId: Encounter(beforeMigration).Id, RuleVersion: CombatEngine.Version, Profiles: profiles));
        Assert.True((await service.Execute(id, gm, migration)).IsSuccess);
        Assert.True(ArenaProjection.Revision(await Read(), player.Id) > ArenaProjection.Revision(beforeMigration, player.Id));
        resume = await Table(new(TableAction.Resume, "Retomar depois da migração")); Assert.True((await service.Execute(id, gm, resume)).IsSuccess);
        Assert.Equal("stale_revision", (await service.Execute(id, player, staleAttack)).Error);
        pause = await Table(new(TableAction.Pause, "Teste da barreira de permissão")); Assert.True((await service.Execute(id, gm, pause)).IsSuccess);
        var revoke = await Table(new(TableAction.SetController, "Revogação sintética", CharacterId: A, UserId: player.Id, Control: false)); Assert.True((await service.Execute(id, gm, revoke)).IsSuccess);
        Assert.Equal(A, (await Read()).Audit[^1].TargetId); Assert.Equal(player.Id, (await Read()).Audit[^1].SubjectUserId);
        Assert.Equal("forbidden", (await service.Execute(id, player, move)).Error); Assert.Empty((await service.TableCheckpoints(id, gm)).Value!);
        Assert.Equal("correction_barrier", (await service.PreviewTable(id, gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table, TableChange: new(TableAction.Correct, "Não ultrapassar revogação", CheckpointRevision: 0)))).Error);
    }
    [PostgresFact]
    public async Task CheckpointAndGameplayRollbackTogetherWhenOutboxFails()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision($"checkpoint-{Guid.NewGuid():N}@dualidade.test", "Mestre", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System); var id = await store.Create(gm.Id, Guid.NewGuid(), "Rollback fixture", default);
        await using (var fail = db.CreateCommand($"ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_table_reject CHECK(campaign_id <> '{id}') NOT VALID")) await fail.ExecuteNonQueryAsync();
        try
        {
            var command = new CampaignCommand(Guid.NewGuid(), 0, CampaignAction.Arena, ArenaChange: new(ArenaAction.SaveMap, Reason: "Fixture", Definition: new("map", "1", "Mapa", "fixture", new(new(0), new(12, 12, 8)), new(.5m), [])));
            await Assert.ThrowsAsync<PostgresException>(async () => await service.Execute(id, gm, command));
            await using var tx = await store.Begin(id, default); Assert.Equal(0, tx.State.Revision); Assert.Null(tx.State.Arena); Assert.Empty(await tx.Checkpoints(default)); Assert.Null(await tx.FindReceipt(gm.Id, command.CommandId, default));
        }
        finally { await using var reset = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_table_reject"); await reset.ExecuteNonQueryAsync(); }
    }

    [PostgresFact]
    public async Task P1A_AssetCatalogRevisionsSurviveGameplayCorrectionAndReconnect()
    {
        var connectionString = Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!;
        Guid campaign = default;
        UserIdentity gm = default!;
        CampaignCommand v1ACommand = default!;
        CampaignAck v1AAck = default!;
        CampaignAck v1ItemAck = default!;
        CampaignAck endV0ScopeAck = default!;
        CampaignAck startV1ScopeAck = default!;
        CampaignAck v1InstanceAck = default!;
        AssetHistory[] historyAtCheckpoint = [];
        long checkpointRevision = -1;

        static ItemModel Item(string version, string name) => new("p1a-item", version, name,
            ItemKind.Tool, "fixture", true, AssetVisibility.Controller, WeightKg: 1, MaximumIntegrity: 100);
        static PropertyDefinition Property(string version, string name) => new("p1a-property", version, name,
            PropertyType.Number, "fixture-unit", [EntityKind.Character], EraseBehavior.Unavailable,
            "fixture", Visibility: AssetVisibility.Controller);
        static ManifestationDefinition Manifestation(string version, string mechanics) => new("p1a-manifestation", version,
            "Manifestação sintética P1-A", "Descrição sintética", mechanics, ManifestationCategory.Special,
            new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(), [],
            "fixture", Verified: true, ManualOnly: true, Visibility: AssetVisibility.Controller);
        static AssetCatalog Catalog(string version, string suffix) => new(
            Items: [Item(version, $"Item {suffix}")],
            Manifestations: [Manifestation(version, $"Mecânica {suffix}")],
            Properties: [Property(version, $"Propriedade {suffix}")]);

        await using (var db = NpgsqlDataSource.Create(connectionString))
        {
            await new PostgresStore(db).Migrate();
            gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
                .Provision($"p1a-catalog-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
            var store = new CampaignStore(db);
            var service = new CampaignService(store, new Codec(), TimeProvider.System);
            campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture P1-A catálogo imutável", default);
            var fixture = ArenaExecutionTests.SetupArena() with
            {
                Id = campaign,
                Members = [new(gm.Id, CampaignRole.GameMaster, "Mestre sintético")],
                Access = [],
                Arena = null,
                Encounters = [],
                Timeline = new(),
                Table = new(),
                Assets = new()
            };
            await using (var seed = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
            {
                seed.Parameters.AddWithValue(JsonSerializer.Serialize(fixture));
                seed.Parameters.AddWithValue(campaign);
                await seed.ExecuteNonQueryAsync();
            }

            async Task<CampaignState> Read()
            {
                await using var tx = await store.Begin(campaign, default);
                return tx.State;
            }
            async Task<CampaignAck> ExecuteAsset(AssetChange change)
            {
                var state = await Read();
                var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Assets, AssetChange: change);
                var result = await service.Execute(campaign, gm, command);
                Assert.True(result.IsSuccess, result.Error);
                return result.Value!;
            }
            async Task<CampaignAck> ExecuteTable(TableChange change)
            {
                var state = await Read();
                var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Table, TableChange: change);
                var beforePreview = JsonSerializer.Serialize(state);
                var preview = await service.PreviewTable(campaign, gm, command);
                Assert.True(preview.IsSuccess, preview.Error);
                Assert.Equal(beforePreview, JsonSerializer.Serialize(await Read()));
                var confirmed = command with { TableChange = change with { Approval = preview.Value!.Approval } };
                var result = await service.Execute(campaign, gm, confirmed);
                Assert.True(result.IsSuccess, result.Error);
                return result.Value!;
            }

            await ExecuteAsset(new(AssetAction.ImportCatalog, Reason: "Publicar baseline V0 sintética", Catalog: Catalog("v0", "V0")));
            await ExecuteAsset(new(AssetAction.CreateItem, Id: "p1a-item-instance-v0", CharacterId: A,
                ModelId: "p1a-item", ModelVersion: "v0", Reason: "Instância V0 sintética"));
            await ExecuteAsset(new(AssetAction.StartScope, Id: "p1a-scope-v0", Reason: "Fixar escopo V0 sintético"));
            await ExecuteAsset(new(AssetAction.RecordManifestation, Id: "p1a-instance-v0", CharacterId: A,
                ScopeId: "p1a-scope-v0", DefinitionId: "p1a-manifestation", DefinitionVersion: "v0",
                Reason: "Instância de manifestação V0 sintética"));

            var beforeV1A = await Read();
            checkpointRevision = beforeV1A.Revision;
            historyAtCheckpoint = beforeV1A.Assets?.History ?? [];
            v1ACommand = new(Guid.NewGuid(), checkpointRevision, CampaignAction.Assets,
                AssetChange: new(AssetAction.ImportCatalog, Reason: "Publicar V1/A sintética", Catalog: Catalog("v1", "V1/A")));
            var v1AResult = await service.Execute(campaign, gm, v1ACommand);
            Assert.True(v1AResult.IsSuccess, v1AResult.Error);
            v1AAck = v1AResult.Value!;
            v1ItemAck = await ExecuteAsset(new(AssetAction.CreateItem, Id: "p1a-item-instance-v1", CharacterId: A,
                ModelId: "p1a-item", ModelVersion: "v1", Reason: "Instância V1/A sintética a ser revertida"));
            endV0ScopeAck = await ExecuteAsset(new(AssetAction.EndScope, Id: "p1a-scope-v0", Reason: "Encerrar escopo V0 antes de V1"));
            startV1ScopeAck = await ExecuteAsset(new(AssetAction.StartScope, Id: "p1a-scope-v1", Reason: "Fixar escopo V1 sintético"));
            v1InstanceAck = await ExecuteAsset(new(AssetAction.RecordManifestation, Id: "p1a-instance-v1", CharacterId: A,
                ScopeId: "p1a-scope-v1", DefinitionId: "p1a-manifestation", DefinitionVersion: "v1",
                Reason: "Instância de manifestação V1/A a ser revertida"));

            await using (var tx = await store.Begin(campaign, default))
                Assert.NotNull(await tx.ReadCheckpoint(checkpointRevision, default));
            var listed = await service.TableCheckpoints(campaign, gm);
            Assert.True(listed.IsSuccess, listed.Error);
            Assert.Contains(listed.Value!, checkpoint => checkpoint.Revision == checkpointRevision);

            await ExecuteTable(new(TableAction.Pause, "Pausar para correção legítima P1-A"));
            var correctionState = await Read();
            var correctionInput = new CampaignCommand(Guid.NewGuid(), correctionState.Revision, CampaignAction.Table,
                TableChange: new(TableAction.Correct, "Reverter gameplay sem reescrever catálogo", CheckpointRevision: checkpointRevision));
            var correctionBeforePreview = JsonSerializer.Serialize(correctionState);
            var correctionPreview = await service.PreviewTable(campaign, gm, correctionInput);
            Assert.True(correctionPreview.IsSuccess, correctionPreview.Error);
            Assert.Equal(correctionBeforePreview, JsonSerializer.Serialize(await Read()));
            var correctionCommand = correctionInput with
            {
                TableChange = correctionInput.TableChange! with { Approval = correctionPreview.Value!.Approval }
            };
            var correctionResult = await service.Execute(campaign, gm, correctionCommand);
            Assert.True(correctionResult.IsSuccess, correctionResult.Error);
        }

        // Nova fonte de conexões e novo CampaignStore/Service: a verificação não depende do objeto anterior.
        await using (var reconnectDb = NpgsqlDataSource.Create(connectionString))
        {
            var reconnectStore = new CampaignStore(reconnectDb);
            var reconnectService = new CampaignService(reconnectStore, new Codec(), TimeProvider.System);
            async Task<CampaignState> Read()
            {
                await using var tx = await reconnectStore.Begin(campaign, default);
                return tx.State;
            }
            var failures = new List<string>();
            void Check(bool condition, string message) { if (!condition) failures.Add(message); }

            var afterCorrection = await Read();
            var catalog = afterCorrection.Assets?.Catalog;
            Check(catalog?.Items?.Any(item => item.Id == "p1a-item" && item.Version == "v1" && item.Name == "Item V1/A") == true,
                "V1/A ItemModel foi perdido após a correção.");
            Check(catalog?.Manifestations?.Any(definition => definition.Id == "p1a-manifestation" && definition.Version == "v1" && definition.Mechanics == "Mecânica V1/A") == true,
                "V1/A ManifestationDefinition foi perdida após a correção.");
            Check(catalog?.Properties?.Any(property => property.Key == "p1a-property" && property.Version == "v1" && property.Name == "Propriedade V1/A") == true,
                "V1/A PropertyDefinition foi perdida após a correção.");

            var oldScope = (afterCorrection.Assets?.Scopes ?? []).SingleOrDefault(scope => scope.Id == "p1a-scope-v0");
            Check(oldScope is { End: null } && oldScope.Pins.Contains(new DefinitionPin("p1a-manifestation", "v0")),
                "Pin V0 do escopo anterior não foi preservado.");
            var oldManifestation = (afterCorrection.Assets?.Instances ?? []).SingleOrDefault(instance => instance.Id == "p1a-instance-v0");
            Check(oldManifestation is { Status: InstanceStatus.Active, DefinitionVersion: "v0" },
                "Instância de manifestação V0 não foi preservada.");
            var oldItem = (afterCorrection.Assets?.Items ?? []).SingleOrDefault(item => item.Id == "p1a-item-instance-v0");
            Check(oldItem is { ModelId: "p1a-item", ModelVersion: "v0" }, "Instância de item V0 não foi preservada.");
            var invalidated = afterCorrection.Table?.Corrections?.SingleOrDefault()?.InvalidatedCommands ?? [];
            var postCheckpointCommands = new[] { v1ACommand.CommandId, v1ItemAck.CommandId, endV0ScopeAck.CommandId,
                startV1ScopeAck.CommandId, v1InstanceAck.CommandId };
            Check(postCheckpointCommands.All(id => invalidated.Contains(id)),
                "A correção não registrou todos os comandos de catálogo/estado posteriores ao checkpoint.");
            Check(postCheckpointCommands.All(id => afterCorrection.Audit.Any(entry => entry.CommandId == id && entry.Action == "Assets")),
                "A auditoria append-only não preservou todos os comandos Assets invalidados.");
            Check(!(afterCorrection.Assets?.Items ?? []).Any(item => item.Id == "p1a-item-instance-v1"),
                "A correção não reverteu a instância de item V1 criada após o checkpoint.");
            Check(!(afterCorrection.Assets?.Scopes ?? []).Any(scope => scope.Id == "p1a-scope-v1"),
                "A correção não reverteu o escopo V1 criado após o checkpoint.");
            Check(!(afterCorrection.Assets?.Instances ?? []).Any(instance => instance.Id == "p1a-instance-v1"),
                "A correção não reverteu a instância de manifestação V1 criada após o checkpoint.");

            await using (var tx = await reconnectStore.Begin(campaign, default))
            {
                var v1AReceipt = await tx.FindReceipt(gm.Id, v1ACommand.CommandId, default);
                var v1InstanceReceipt = await tx.FindReceipt(gm.Id, v1InstanceAck.CommandId, default);
                Check(v1AReceipt is not null && v1InstanceReceipt is not null,
                    "Recibos dos comandos Assets invalidados não sobreviveram à correção/reconexão.");
            }
            var replayRevision = afterCorrection.Revision;
            var replay = await reconnectService.Execute(campaign, gm, v1ACommand);
            var afterReplay = await Read();
            Check(replay.IsSuccess && replay.Value == v1AAck, "Replay do comando V1/A não devolveu o recibo original.");
            Check(afterReplay.Revision == replayRevision, "Replay do comando V1/A alterou a campanha.");

            async Task<(Guid CommandId, bool Success, string? Error, bool Unchanged, bool NoReceipt)> TryImport(AssetCatalog incoming, string reason)
            {
                var before = await Read();
                var commandId = Guid.NewGuid();
                var command = new CampaignCommand(commandId, before.Revision, CampaignAction.Assets,
                    AssetChange: new(AssetAction.ImportCatalog, Reason: reason, Catalog: incoming));
                var result = await reconnectService.Execute(campaign, gm, command);
                var after = await Read();
                await using var tx = await reconnectStore.Begin(campaign, default);
                var receipt = await tx.FindReceipt(gm.Id, commandId, default);
                return (commandId, result.IsSuccess, result.Error,
                    JsonSerializer.Serialize(before) == JsonSerializer.Serialize(after), receipt is null);
            }

            var alteredItem = await TryImport(new(Items: [Item("v1", "Item V1/B")]), "Tentar adulterar V1/B do ItemModel");
            var alteredManifestation = await TryImport(new(Manifestations: [Manifestation("v1", "Mecânica V1/B")]), "Tentar adulterar V1/B da ManifestationDefinition");
            var alteredProperty = await TryImport(new(Properties: [Property("v1", "Propriedade V1/B")]), "Tentar adulterar V1/B da PropertyDefinition");
            Check(!alteredItem.Success && alteredItem.Error == "catalog_revision_conflict" && alteredItem.Unchanged && alteredItem.NoReceipt,
                $"ItemModel V1/B deveria conflitar atomicamente; sucesso={alteredItem.Success}, erro={alteredItem.Error}, estado_inalterado={alteredItem.Unchanged}, sem_recibo={alteredItem.NoReceipt}.");
            Check(!alteredManifestation.Success && alteredManifestation.Error == "catalog_revision_conflict" && alteredManifestation.Unchanged && alteredManifestation.NoReceipt,
                $"ManifestationDefinition V1/B deveria conflitar atomicamente; sucesso={alteredManifestation.Success}, erro={alteredManifestation.Error}, estado_inalterado={alteredManifestation.Unchanged}, sem_recibo={alteredManifestation.NoReceipt}.");
            Check(!alteredProperty.Success && alteredProperty.Error == "catalog_revision_conflict" && alteredProperty.Unchanged && alteredProperty.NoReceipt,
                $"PropertyDefinition V1/B deveria conflitar atomicamente; sucesso={alteredProperty.Success}, erro={alteredProperty.Error}, estado_inalterado={alteredProperty.Unchanged}, sem_recibo={alteredProperty.NoReceipt}.");

            var identicalV1A = await TryImport(Catalog("v1", "V1/A"), "Reimportar conteúdo idêntico V1/A");
            Check(identicalV1A.Success, $"Reimportação idêntica de V1/A deveria ser aceita; erro={identicalV1A.Error}.");

            var beforeV2 = await Read();
            var v2Command = new CampaignCommand(Guid.NewGuid(), beforeV2.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.ImportCatalog, Reason: "Publicar V2 legítima sintética", Catalog: Catalog("v2", "V2")));
            var v2Result = await reconnectService.Execute(campaign, gm, v2Command);
            Check(v2Result.IsSuccess, $"V2 legítima deveria ser aceita; erro={v2Result.Error}.");

            var afterV2 = await Read();
            Check(afterV2.Assets?.Catalog?.Items?.Any(item => item.Id == "p1a-item" && item.Version == "v2") == true,
                "ItemModel V2 não foi publicado.");
            Check(afterV2.Assets?.Catalog?.Manifestations?.Any(definition => definition.Id == "p1a-manifestation" && definition.Version == "v2") == true,
                "ManifestationDefinition V2 não foi publicada.");
            Check(afterV2.Assets?.Catalog?.Properties?.Any(property => property.Key == "p1a-property" && property.Version == "v2") == true,
                "PropertyDefinition V2 não foi publicada.");

            async Task ExecuteAsset(AssetChange change)
            {
                var state = await Read();
                var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Assets, AssetChange: change);
                var result = await reconnectService.Execute(campaign, gm, command);
                Assert.True(result.IsSuccess, result.Error);
            }
            await ExecuteAsset(new(AssetAction.EndScope, Id: "p1a-scope-v0", Reason: "Encerrar escopo V0 sintético"));
            await ExecuteAsset(new(AssetAction.StartScope, Id: "p1a-scope-v2", Reason: "Fixar escopo V2 sintético"));
            await ExecuteAsset(new(AssetAction.CreateItem, Id: "p1a-item-instance-v2", CharacterId: A,
                ModelId: "p1a-item", ModelVersion: "v2", Reason: "Instância V2 sintética"));
            await ExecuteAsset(new(AssetAction.RecordManifestation, Id: "p1a-instance-v2", CharacterId: A,
                ScopeId: "p1a-scope-v2", DefinitionId: "p1a-manifestation", DefinitionVersion: "v2",
                Reason: "Instância de manifestação V2 sintética"));

            var final = await Read();
            var newScope = (final.Assets?.Scopes ?? []).SingleOrDefault(scope => scope.Id == "p1a-scope-v2");
            Check(newScope is { End: null } && newScope.Pins.Contains(new DefinitionPin("p1a-manifestation", "v2")),
                "Novo escopo não fixou a revisão V2.");
            Check((final.Assets?.Instances ?? []).Any(instance => instance.Id == "p1a-instance-v0" && instance.DefinitionVersion == "v0"),
                "A instância antiga deixou de apontar para V0 após V2.");
            Check((final.Assets?.Instances ?? []).Any(instance => instance.Id == "p1a-instance-v2" && instance.DefinitionVersion == "v2"),
                "A nova instância não apontou para V2.");
            Check((final.Assets?.Items ?? []).Any(item => item.Id == "p1a-item-instance-v0" && item.ModelVersion == "v0"),
                "A cópia antiga deixou de apontar para ItemModel V0.");
            Check((final.Assets?.Items ?? []).Any(item => item.Id == "p1a-item-instance-v2" && item.ModelVersion == "v2"),
                "A nova cópia não apontou para ItemModel V2.");

            Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        }
    }

    [PostgresFact]
    public async Task P1A_CatalogOriginsRemainHistoricalAcrossSafeCorrectionWithoutGrantingAccess()
    {
        var connectionString = Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!;
        Guid campaign = default;
        UserIdentity gm = default!;
        UserIdentity player = default!;
        CampaignCommand importV1Command = default!;
        CampaignAck importV1Ack = default!;
        Guid correctionCommandId = default;
        long sourceCheckpointRevision = -1;
        var sourceAcks = new List<CampaignAck>();
        var invalidatedAcks = new List<CampaignAck>();

        static ManifestationDefinition TechniqueDefinition(string version, string mechanics) => new(
            "p1a-technique-manifestation", version, "Manifestação técnica P1-A", "Descrição sintética", mechanics,
            ManifestationCategory.Innate, new(EntityKind.Character, TechniqueId: "p1a-technique-origin"),
            new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(), [],
            "fixture", Verified: true, ManualOnly: true, Visibility: AssetVisibility.Controller);

        static ManifestationDefinition RelicDefinition(string version, string mechanics) => new(
            "p1a-relic-manifestation", version, "Manifestação de relíquia P1-A", "Descrição sintética", mechanics,
            ManifestationCategory.Relic, new(EntityKind.Relic, RelicId: "p1a-relic-origin"),
            new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(), [],
            "fixture", Verified: true, ManualOnly: true, Visibility: AssetVisibility.Controller);

        static AssetCatalog Catalog(string version, string suffix) => new(Manifestations:
        [
            TechniqueDefinition(version, $"Técnica {suffix}"),
            RelicDefinition(version, $"Relíquia {suffix}")
        ]);
        static ItemModel UnrelatedArchiveItem() => new("p1a-archive-independent-item", "v1",
            "Item independente do arquivo", ItemKind.Tool, "fixture", true, AssetVisibility.Controller,
            WeightKg: 1, MaximumIntegrity: 100);

        await using (var db = NpgsqlDataSource.Create(connectionString))
        {
            await new PostgresStore(db).Migrate();
            var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
            gm = await accounts.Provision($"p1a-origins-gm-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
            player = await accounts.Provision($"p1a-origins-player-{Guid.NewGuid():N}@dualidade.test", "Jogador sintético", "fixture_password_only_42!");
            var store = new CampaignStore(db);
            var service = new CampaignService(store, new Codec(), TimeProvider.System);
            campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture P1-A origens históricas", default);
            var fixture = ArenaExecutionTests.SetupArena() with
            {
                Id = campaign,
                Members = [new(gm.Id, CampaignRole.GameMaster, "Mestre sintético"), new(player.Id, CampaignRole.Player, "Jogador sintético")],
                Access = [new(A, player.Id, true)],
                Arena = null,
                Encounters = [],
                Timeline = new(),
                Table = new(),
                Assets = new()
            };
            await using (var seed = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
            {
                seed.Parameters.AddWithValue(JsonSerializer.Serialize(fixture));
                seed.Parameters.AddWithValue(campaign);
                await seed.ExecuteNonQueryAsync();
            }

            async Task<CampaignState> Read()
            {
                await using var tx = await store.Begin(campaign, default);
                return tx.State;
            }
            async Task<CampaignAck> ExecuteAsset(AssetChange change, bool invalidated = false)
            {
                var state = await Read();
                var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = change.Reason ?? "Fixture P1-A origens" });
                var result = await service.Execute(campaign, gm, command);
                Assert.True(result.IsSuccess, result.Error);
                if (invalidated) invalidatedAcks.Add(result.Value!);
                else sourceAcks.Add(result.Value!);
                return result.Value!;
            }
            async Task<CampaignCommand> Table(TableChange change)
            {
                var state = await Read();
                var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Table, TableChange: change);
                var before = JsonSerializer.Serialize(state);
                var preview = await service.PreviewTable(campaign, gm, command);
                Assert.True(preview.IsSuccess, preview.Error);
                Assert.Equal(before, JsonSerializer.Serialize(await Read()));
                return command with { TableChange = change with { Approval = preview.Value!.Approval } };
            }

            // As fontes são criadas depois do checkpoint 0. A técnica pertence a B,
            // não ao personagem A controlado pelo jogador sintético; a Relíquia não tem vínculo.
            await ExecuteAsset(new(AssetAction.SaveSoul, Soul: new("p1a-technique-soul", "Alma técnica", B)));
            await ExecuteAsset(new(AssetAction.SaveTechnique, Technique: new("p1a-technique-origin", "Técnica original", "Fixture", "", "")));
            await ExecuteAsset(new(AssetAction.AssignTechnique, TechniqueId: "p1a-technique-origin", SoulId: "p1a-technique-soul"));
            await ExecuteAsset(new(AssetAction.SaveSoul, Soul: new("p1a-relic-soul", "Alma da relíquia", FrederickException: true)));
            await ExecuteAsset(new(AssetAction.SaveRelic, Relic: new("p1a-relic-origin", "Relíquia original",
                "p1a-relic-soul", "Personalidade", "História", "Mundo interno", "Forma", 100, 100)));

            // Esta revisão contém a identidade/proveniência ativa e a titularidade da técnica;
            // o checkpoint será materializado pelo próximo comando Assets reversível.
            sourceCheckpointRevision = (await Read()).Revision;
            var checkpointsBeforeTrigger = await service.TableCheckpoints(campaign, gm);
            Assert.True(checkpointsBeforeTrigger.IsSuccess, checkpointsBeforeTrigger.Error);
            Assert.DoesNotContain(checkpointsBeforeTrigger.Value!,
                checkpoint => checkpoint.Revision == sourceCheckpointRevision);

            // A revisão não cria checkpoint por si só. O primeiro comando Assets
            // reversível seguinte salva, pela rotina pública, a fronteira segura anterior.
            await ExecuteAsset(new(AssetAction.SaveTechnique,
                Technique: new("p1a-technique-origin", "Técnica editada após checkpoint", "Fixture editada", "", "")),
                invalidated: true);

            var listedCheckpoints = await service.TableCheckpoints(campaign, gm);
            Assert.True(listedCheckpoints.IsSuccess, listedCheckpoints.Error);
            Assert.Contains(listedCheckpoints.Value!, checkpoint => checkpoint.Revision == sourceCheckpointRevision
                && checkpoint.Action == "Assets" && checkpoint.ActorId == gm.Id);

            await using (var tx = await store.Begin(campaign, default))
            {
                var saved = await tx.ReadCheckpoint(sourceCheckpointRevision, default);
                Assert.NotNull(saved);
                Assert.Equal(sourceCheckpointRevision, saved!.Revision);
                var savedAssets = saved.Assets!;
                Assert.Contains(savedAssets.Souls ?? [], soul => soul.Id == "p1a-technique-soul" && soul.CharacterId == B);
                Assert.Contains(savedAssets.Souls ?? [], soul => soul.Id == "p1a-relic-soul" && soul.FrederickException);
                Assert.Contains(savedAssets.Techniques ?? [], technique => technique.Id == "p1a-technique-origin"
                    && technique.Name == "Técnica original" && !technique.Sealed);
                Assert.Contains(savedAssets.Ownership ?? [], ownership => ownership.TechniqueId == "p1a-technique-origin"
                    && ownership.SoulId == "p1a-technique-soul");
                Assert.Contains(savedAssets.Relics ?? [], relic => relic.Id == "p1a-relic-origin"
                    && relic.Name == "Relíquia original" && relic.OriginalSoulId == "p1a-relic-soul"
                    && relic.MaximumIntegrity == 100 && relic.Integrity > 0);
                Assert.Empty(savedAssets.Bonds ?? []);
                Assert.Empty(savedAssets.Instances ?? []);
                Assert.DoesNotContain(savedAssets.Catalog?.Manifestations ?? [],
                    definition => definition.Id is "p1a-technique-manifestation" or "p1a-relic-manifestation");
                Assert.DoesNotContain(savedAssets.Scopes ?? [], scope => scope.Id == "p1a-origin-scope-v1");
            }

            // A segunda atualização mutável também é posterior ao checkpoint.
            await ExecuteAsset(new(AssetAction.SaveRelic,
                Relic: new("p1a-relic-origin", "Relíquia editada após checkpoint", "p1a-relic-soul",
                    "Personalidade editada", "História editada", "Mundo interno editado", "Forma", 100, 100)),
                invalidated: true);

            var beforeImport = await Read();
            importV1Command = new(Guid.NewGuid(), beforeImport.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.ImportCatalog, Reason: "Publicar V1/A com origens pós-checkpoint", Catalog: Catalog("v1", "V1/A")));
            var imported = await service.Execute(campaign, gm, importV1Command);
            Assert.True(imported.IsSuccess, imported.Error);
            importV1Ack = imported.Value!;
            invalidatedAcks.Add(importV1Ack);

            var startScopeAck = await ExecuteAsset(
                new(AssetAction.StartScope, Id: "p1a-origin-scope-v1", Reason: "Fixar V1 antes da correção"),
                invalidated: true);

            var pause = await Table(new(TableAction.Pause, "Pausar antes da correção das origens"));
            Assert.True((await service.Execute(campaign, gm, pause)).IsSuccess);

            // A tentativa de voltar ao checkpoint 0 apagaria Souls/Ownership/Relic
            // e deve continuar bloqueada pela regra L08. Preview é read-only e não cria recibo.
            var beforeBlockedCorrection = await Read();
            var blockedCorrection = new CampaignCommand(Guid.NewGuid(), beforeBlockedCorrection.Revision,
                CampaignAction.Table, TableChange: new(TableAction.Correct,
                    "Não reverter identidade ou acesso protegido", CheckpointRevision: 0));
            var blockedJson = JsonSerializer.Serialize(beforeBlockedCorrection);
            var blockedPreview = await service.PreviewTable(campaign, gm, blockedCorrection);
            Assert.False(blockedPreview.IsSuccess);
            Assert.Equal("relic_access_correction_barrier", blockedPreview.Error);
            Assert.Equal(blockedJson, JsonSerializer.Serialize(await Read()));
            await using (var tx = await store.Begin(campaign, default))
                Assert.Null(await tx.FindReceipt(gm.Id, blockedCorrection.CommandId, default));

            // Correção legítima: o checkpoint contém os fatos de acesso protegidos;
            // somente atualizações mutáveis, catálogo e estado de escopo estão depois dele.
            var correction = await Table(new(TableAction.Correct,
                "Reverter edição mutável sem apagar catálogo publicado", CheckpointRevision: sourceCheckpointRevision));
            Assert.True((await service.Execute(campaign, gm, correction)).IsSuccess);
            correctionCommandId = correction.CommandId;
            Assert.Equal(importV1Ack.CommandId, importV1Command.CommandId);
            Assert.NotEqual(Guid.Empty, startScopeAck.CommandId);
        }

        // Reconexão real: nenhuma asserção depende dos objetos de serviço anteriores.
        await using (var reconnectDb = NpgsqlDataSource.Create(connectionString))
        {
            var store = new CampaignStore(reconnectDb);
            var service = new CampaignService(store, new Codec(), TimeProvider.System);
            async Task<CampaignState> Read()
            {
                await using var tx = await store.Begin(campaign, default);
                return tx.State;
            }
            async Task<(bool Success, string? Error, bool Unchanged, bool NoReceipt)> TryAsset(AssetChange change)
            {
                var before = await Read();
                var commandId = Guid.NewGuid();
                var command = new CampaignCommand(commandId, before.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = change.Reason ?? "Fixture P1-A origem" });
                var result = await service.Execute(campaign, gm, command);
                var after = await Read();
                await using var tx = await store.Begin(campaign, default);
                var receipt = await tx.FindReceipt(gm.Id, commandId, default);
                return (result.IsSuccess, result.Error,
                    JsonSerializer.Serialize(before) == JsonSerializer.Serialize(after), receipt is null);
            }
            await using (var tableRuleVersion = reconnectDb.CreateCommand("SELECT rule_version FROM campaign_events WHERE campaign_id=$1 AND command_id=$2"))
            {
                tableRuleVersion.Parameters.AddWithValue(campaign);
                tableRuleVersion.Parameters.AddWithValue(correctionCommandId);
                Assert.Equal("table-2", await tableRuleVersion.ExecuteScalarAsync());
            }

            var restored = await Read();
            var assets = restored.Assets!;
            Assert.Contains(assets.Catalog?.Manifestations ?? [], d => d.Id == "p1a-technique-manifestation" && d.Version == "v1");
            Assert.Contains(assets.Catalog?.Manifestations ?? [], d => d.Id == "p1a-relic-manifestation" && d.Version == "v1");
            Assert.Contains(assets.CatalogOrigins?.Techniques ?? [], origin => origin.Id == "p1a-technique-origin");
            Assert.Contains(assets.CatalogOrigins?.Relics ?? [], origin => origin.Id == "p1a-relic-origin"
                && origin.OriginalSoulId == "p1a-relic-soul" && origin.MaximumIntegrity == 100);
            Assert.Contains(assets.CatalogOrigins?.Souls ?? [], origin => origin.Id == "p1a-relic-soul" && origin.FrederickException == true);

            Assert.Contains(assets.Souls ?? [], soul => soul.Id == "p1a-technique-soul" && soul.CharacterId == B);
            Assert.Contains(assets.Souls ?? [], soul => soul.Id == "p1a-relic-soul" && soul.FrederickException);
            Assert.Contains(assets.Techniques ?? [], technique => technique.Id == "p1a-technique-origin"
                && technique.Name == "Técnica original" && !technique.Sealed);
            Assert.Contains(assets.Ownership ?? [], ownership => ownership.TechniqueId == "p1a-technique-origin"
                && ownership.SoulId == "p1a-technique-soul");
            Assert.Contains(assets.Relics ?? [], relic => relic.Id == "p1a-relic-origin"
                && relic.Name == "Relíquia original" && relic.OriginalSoulId == "p1a-relic-soul"
                && relic.MaximumIntegrity == 100 && relic.Integrity > 0);
            Assert.Empty(assets.Bonds ?? []);
            Assert.Empty(assets.Instances ?? []);
            Assert.Empty(assets.Scopes ?? []);

            Assert.DoesNotContain(assets.History ?? [], history => invalidatedAcks.Any(ack => ack.CommandId == history.CommandId));
            Assert.All(sourceAcks, ack => Assert.Contains(assets.History ?? [], history => history.CommandId == ack.CommandId));
            Assert.DoesNotContain(assets.Ownership ?? [], ownership => ownership.SoulId == "p1a-relic-soul");

            var techniqueDefinition = assets.Catalog!.Manifestations!.Single(d => d.Id == "p1a-technique-manifestation" && d.Version == "v1");
            Assert.False(TechniqueOriginRules.CanUse(assets, techniqueDefinition, A));
            Assert.False(AssetEngine.TechniqueAccess(assets, "p1a-technique-origin", A));
            Assert.True(AssetEngine.TechniqueAccess(assets, "p1a-technique-origin", B));

            var playerProjection = AccessPolicy.Project(restored, player.Id)!;
            Assert.Null(playerProjection.Assets!.Private);
            Assert.DoesNotContain(playerProjection.Assets.Definitions, d => d.Id is "p1a-technique-manifestation" or "p1a-relic-manifestation");
            Assert.Empty(playerProjection.Assets.Techniques);
            Assert.Empty(playerProjection.Assets.Relics);
            var playerProjectionJson = JsonSerializer.Serialize(playerProjection);
            Assert.False(playerProjectionJson.Contains("p1a-technique-origin", StringComparison.Ordinal));
            Assert.False(playerProjectionJson.Contains("p1a-relic-origin", StringComparison.Ordinal));

            var correctionRecord = restored.Table?.Corrections?.SingleOrDefault();
            Assert.NotNull(correctionRecord);
            Assert.All(invalidatedAcks, ack => Assert.Contains(ack.CommandId, correctionRecord!.InvalidatedCommands));
            Assert.All(sourceAcks, ack => Assert.DoesNotContain(ack.CommandId, correctionRecord!.InvalidatedCommands));
            Assert.All(sourceAcks.Concat(invalidatedAcks), ack => Assert.Contains(restored.Audit,
                entry => entry.CommandId == ack.CommandId && entry.Action == "Assets"));
            await using (var tx = await store.Begin(campaign, default))
                foreach (var ack in sourceAcks.Concat(invalidatedAcks))
                    Assert.NotNull(await tx.FindReceipt(gm.Id, ack.CommandId, default));

            var replayRevision = restored.Revision;
            var replay = await service.Execute(campaign, gm, importV1Command);
            Assert.True(replay.IsSuccess, replay.Error);
            Assert.Equal(importV1Ack, replay.Value);
            Assert.Equal(replayRevision, (await Read()).Revision);

            // Campanha descartável separada: o arquivo privado existe, mas as fontes
            // ativas estão ausentes. A importação de V2 e identidades divergentes falham
            // transacionalmente; a reconstituição exata e o vínculo explícito são testados
            // pelo CampaignService/PostgreSQL, não por mutação direta do banco.
            var reactivationCampaign = await store.Create(gm.Id, Guid.NewGuid(),
                "Fixture P1-A reativação explícita de origens", default);
            var archiveOnlyAssets = assets with
            {
                Souls = [],
                Techniques = [],
                Ownership = [],
                Relics = [],
                Bonds = [],
                History = []
            };
            var reactivationFixture = ArenaExecutionTests.SetupArena() with
            {
                Id = reactivationCampaign,
                Members = [new(gm.Id, CampaignRole.GameMaster, "Mestre sintético"), new(player.Id, CampaignRole.Player, "Jogador sintético")],
                Access = [new(A, player.Id, true)],
                Arena = null,
                Encounters = [],
                Timeline = new(),
                Table = new(),
                Assets = archiveOnlyAssets
            };
            await using (var seed = reconnectDb.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
            {
                seed.Parameters.AddWithValue(JsonSerializer.Serialize(reactivationFixture));
                seed.Parameters.AddWithValue(reactivationCampaign);
                await seed.ExecuteNonQueryAsync();
            }

            async Task<CampaignState> ReadReactivation()
            {
                await using var tx = await store.Begin(reactivationCampaign, default);
                return tx.State;
            }
            async Task<(bool Success, string? Error, bool Unchanged, bool NoReceipt)> TryReactivationAsset(AssetChange change)
            {
                var before = await ReadReactivation();
                var commandId = Guid.NewGuid();
                var command = new CampaignCommand(commandId, before.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = change.Reason ?? "Fixture P1-A reativação" });
                var result = await service.Execute(reactivationCampaign, gm, command);
                var after = await ReadReactivation();
                await using var tx = await store.Begin(reactivationCampaign, default);
                var receipt = await tx.FindReceipt(gm.Id, commandId, default);
                return (result.IsSuccess, result.Error,
                    JsonSerializer.Serialize(before) == JsonSerializer.Serialize(after), receipt is null);
            }

            var archiveOnlyState = await ReadReactivation();
            var archiveOnlyAssetState = archiveOnlyState.Assets!;
            Assert.Contains(archiveOnlyAssetState.CatalogOrigins?.Techniques ?? [], origin => origin.Id == "p1a-technique-origin");
            Assert.Contains(archiveOnlyAssetState.CatalogOrigins?.Relics ?? [], origin => origin.Id == "p1a-relic-origin");
            Assert.Empty(archiveOnlyAssetState.Souls ?? []);
            Assert.Empty(archiveOnlyAssetState.Techniques ?? []);
            Assert.Empty(archiveOnlyAssetState.Ownership ?? []);
            Assert.Empty(archiveOnlyAssetState.Relics ?? []);
            Assert.Empty(archiveOnlyAssetState.Bonds ?? []);
            var archiveOnlyProjection = AccessPolicy.Project(archiveOnlyState, player.Id)!;
            Assert.Null(archiveOnlyProjection.Assets!.Private);
            Assert.Empty(archiveOnlyProjection.Assets.Definitions);
            Assert.Empty(archiveOnlyProjection.Assets.Techniques);
            Assert.Empty(archiveOnlyProjection.Assets.Relics);
            var archivedOriginsJson = JsonSerializer.Serialize(archiveOnlyAssetState.CatalogOrigins);

            // O arquivo histórico não é uma fonte ativa, mas também não pode bloquear
            // uma reimportação idêntica já publicada. O import valida apenas o payload
            // recebido; revisões históricas não são revalidadas contra fontes ausentes.
            var identicalV1AWithoutSources = await TryReactivationAsset(new(AssetAction.ImportCatalog,
                Reason: "Reimportar V1/A idêntica sem fontes ativas", Catalog: Catalog("v1", "V1/A")));
            Assert.True(identicalV1AWithoutSources.Success, identicalV1AWithoutSources.Error);
            Assert.False(identicalV1AWithoutSources.NoReceipt);
            var afterIdenticalV1AWithoutSources = await ReadReactivation();
            var afterIdenticalV1AAssets = afterIdenticalV1AWithoutSources.Assets!;
            Assert.Contains(afterIdenticalV1AAssets.Catalog!.Manifestations ?? [],
                definition => definition.Id == "p1a-technique-manifestation" && definition.Version == "v1"
                    && definition.Mechanics == "Técnica V1/A");
            Assert.Equal(archivedOriginsJson, JsonSerializer.Serialize(afterIdenticalV1AAssets.CatalogOrigins));
            Assert.Empty(afterIdenticalV1AAssets.Souls ?? []);
            Assert.Empty(afterIdenticalV1AAssets.Techniques ?? []);
            Assert.Empty(afterIdenticalV1AAssets.Ownership ?? []);
            Assert.Empty(afterIdenticalV1AAssets.Relics ?? []);
            Assert.Empty(afterIdenticalV1AAssets.Bonds ?? []);
            Assert.False(AssetEngine.TechniqueAccess(afterIdenticalV1AAssets, "p1a-technique-origin", A));
            Assert.False(AssetEngine.TechniqueAccess(afterIdenticalV1AAssets, "p1a-technique-origin", B));

            var conflictingV1BWithoutSources = await TryReactivationAsset(new(AssetAction.ImportCatalog,
                Reason: "Rejeitar adulteração V1/B sem fontes ativas", Catalog: Catalog("v1", "V1/B")));
            Assert.False(conflictingV1BWithoutSources.Success);
            Assert.Equal("catalog_revision_conflict", conflictingV1BWithoutSources.Error);
            Assert.True(conflictingV1BWithoutSources.Unchanged);
            Assert.True(conflictingV1BWithoutSources.NoReceipt);

            // ItemModel sem relação com as origens históricas deve continuar importável.
            var unrelatedItemImport = await TryReactivationAsset(new(AssetAction.ImportCatalog,
                Reason: "Importar ItemModel independente sem fontes ativas",
                Catalog: new(Items: [UnrelatedArchiveItem()])));
            Assert.True(unrelatedItemImport.Success, unrelatedItemImport.Error);
            Assert.False(unrelatedItemImport.NoReceipt);
            var afterUnrelatedItemImport = await ReadReactivation();
            var afterUnrelatedItemAssets = afterUnrelatedItemImport.Assets!;
            Assert.Contains(afterUnrelatedItemAssets.Catalog!.Items ?? [],
                item => item.Id == "p1a-archive-independent-item" && item.Version == "v1"
                    && item.Name == "Item independente do arquivo");
            Assert.Equal(archivedOriginsJson, JsonSerializer.Serialize(afterUnrelatedItemAssets.CatalogOrigins));
            Assert.Empty(afterUnrelatedItemAssets.Souls ?? []);
            Assert.Empty(afterUnrelatedItemAssets.Techniques ?? []);
            Assert.Empty(afterUnrelatedItemAssets.Ownership ?? []);
            Assert.Empty(afterUnrelatedItemAssets.Relics ?? []);
            Assert.Empty(afterUnrelatedItemAssets.Bonds ?? []);
            Assert.False(AssetEngine.TechniqueAccess(afterUnrelatedItemAssets, "p1a-technique-origin", A));
            Assert.False(AssetEngine.TechniqueAccess(afterUnrelatedItemAssets, "p1a-technique-origin", B));

            // Scope válido fixa V1 mesmo sem fontes ativas; a execução real continua negada.
            var archiveOnlyV1Scope = await TryReactivationAsset(new(AssetAction.StartScope,
                Id: "p1a-archive-only-v1-scope", Reason: "Fixar V1 no arquivo sem fontes ativas"));
            Assert.True(archiveOnlyV1Scope.Success, archiveOnlyV1Scope.Error);
            var archiveOnlyScopedState = await ReadReactivation();
            var archiveOnlyScopeRecord = (archiveOnlyScopedState.Assets!.Scopes ?? [])
                .Single(scope => scope.Id == "p1a-archive-only-v1-scope" && scope.End is null);
            Assert.Contains(archiveOnlyScopeRecord.Pins,
                pin => pin == new DefinitionPin("p1a-technique-manifestation", "v1"));
            Assert.Contains(archiveOnlyScopeRecord.Pins,
                pin => pin == new DefinitionPin("p1a-relic-manifestation", "v1"));

            var unavailableArchivedTechniqueUse = await TryReactivationAsset(new(AssetAction.RecordManifestation,
                Id: "p1a-archive-only-technique-denied", CharacterId: A,
                ScopeId: "p1a-archive-only-v1-scope", DefinitionId: "p1a-technique-manifestation",
                DefinitionVersion: "v1"));
            Assert.False(unavailableArchivedTechniqueUse.Success);
            Assert.Equal("manifestation_access_denied", unavailableArchivedTechniqueUse.Error);
            Assert.True(unavailableArchivedTechniqueUse.Unchanged);
            Assert.True(unavailableArchivedTechniqueUse.NoReceipt);

            var unavailableArchivedRelicUse = await TryReactivationAsset(new(AssetAction.RecordManifestation,
                Id: "p1a-archive-only-relic-denied", CharacterId: A,
                ScopeId: "p1a-archive-only-v1-scope", DefinitionId: "p1a-relic-manifestation",
                DefinitionVersion: "v1"));
            Assert.False(unavailableArchivedRelicUse.Success);
            Assert.Equal("manifestation_access_denied", unavailableArchivedRelicUse.Error);
            Assert.True(unavailableArchivedRelicUse.Unchanged);
            Assert.True(unavailableArchivedRelicUse.NoReceipt);

            var closeArchiveOnlyV1Scope = await TryReactivationAsset(new(AssetAction.EndScope,
                Id: "p1a-archive-only-v1-scope", Reason: "Encerrar scope de legado antes da reconstituição"));
            Assert.True(closeArchiveOnlyV1Scope.Success, closeArchiveOnlyV1Scope.Error);

            var missingSourceV2 = await TryReactivationAsset(
                new(AssetAction.ImportCatalog, Reason: "V2 sem fontes ativas", Catalog: Catalog("v2", "V2")));
            Assert.False(missingSourceV2.Success);
            Assert.Equal("catalog_reference_missing", missingSourceV2.Error);
            Assert.True(missingSourceV2.Unchanged);
            Assert.True(missingSourceV2.NoReceipt);

            var wrongSoul = await TryReactivationAsset(new(AssetAction.SaveSoul,
                Soul: new("p1a-relic-soul", "Alma divergente", FrederickException: false)));
            Assert.False(wrongSoul.Success);
            Assert.Equal("soul_identity_pinned", wrongSoul.Error);
            Assert.True(wrongSoul.Unchanged);
            Assert.True(wrongSoul.NoReceipt);

            var wrongRelic = await TryReactivationAsset(new(AssetAction.SaveRelic,
                Relic: new("p1a-relic-origin", "Relíquia divergente", "p1a-relic-soul",
                    "Personalidade", "História", "Mundo interno", "Forma", 100, 200)));
            Assert.False(wrongRelic.Success);
            Assert.Equal("relic_identity_pinned", wrongRelic.Error);
            Assert.True(wrongRelic.Unchanged);
            Assert.True(wrongRelic.NoReceipt);

            var restoredTechniqueSoul = await TryReactivationAsset(new(AssetAction.SaveSoul,
                Soul: new("p1a-technique-soul", "Alma técnica", B)));
            Assert.True(restoredTechniqueSoul.Success, restoredTechniqueSoul.Error);
            Assert.False(restoredTechniqueSoul.NoReceipt);
            var restoredTechnique = await TryReactivationAsset(new(AssetAction.SaveTechnique,
                Technique: new("p1a-technique-origin", "Técnica reconstituída explicitamente", "Fixture", "", "")));
            Assert.True(restoredTechnique.Success, restoredTechnique.Error);
            Assert.False(restoredTechnique.NoReceipt);
            var restoredOwnership = await TryReactivationAsset(new(AssetAction.AssignTechnique,
                TechniqueId: "p1a-technique-origin", SoulId: "p1a-technique-soul"));
            Assert.True(restoredOwnership.Success, restoredOwnership.Error);
            Assert.False(restoredOwnership.NoReceipt);
            var restoredRelicSoul = await TryReactivationAsset(new(AssetAction.SaveSoul,
                Soul: new("p1a-relic-soul", "Alma da relíquia", FrederickException: true)));
            Assert.True(restoredRelicSoul.Success, restoredRelicSoul.Error);
            Assert.False(restoredRelicSoul.NoReceipt);
            var restoredRelic = await TryReactivationAsset(new(AssetAction.SaveRelic,
                Relic: new("p1a-relic-origin", "Relíquia original", "p1a-relic-soul",
                    "Personalidade", "História", "Mundo interno", "Forma", 100, 100)));
            Assert.True(restoredRelic.Success, restoredRelic.Error);
            Assert.False(restoredRelic.NoReceipt);

            var reactivatedV2 = await TryReactivationAsset(
                new(AssetAction.ImportCatalog, Reason: "V2 após reconstituição explícita das fontes", Catalog: Catalog("v2", "V2")));
            Assert.True(reactivatedV2.Success, reactivatedV2.Error);
            Assert.False(reactivatedV2.NoReceipt);
            var reactivatedState = await ReadReactivation();
            Assert.False(AssetEngine.TechniqueAccess(reactivatedState.Assets!, "p1a-technique-origin", A));
            Assert.True(AssetEngine.TechniqueAccess(reactivatedState.Assets!, "p1a-technique-origin", B));
            Assert.Empty(reactivatedState.Assets!.Bonds ?? []);

            var reactivatedScope = await TryReactivationAsset(
                new(AssetAction.StartScope, Id: "p1a-reactivated-scope-v2", Reason: "Fixar V2 após reativação explícita"));
            Assert.True(reactivatedScope.Success, reactivatedScope.Error);
            var noTechniqueAccess = await TryReactivationAsset(new(AssetAction.RecordManifestation,
                Id: "p1a-reactivated-technique-denied", CharacterId: A,
                ScopeId: "p1a-reactivated-scope-v2", DefinitionId: "p1a-technique-manifestation",
                DefinitionVersion: "v2"));
            Assert.False(noTechniqueAccess.Success);
            Assert.Equal("manifestation_access_denied", noTechniqueAccess.Error);
            Assert.True(noTechniqueAccess.Unchanged);
            Assert.True(noTechniqueAccess.NoReceipt);

            var noBondUse = await TryReactivationAsset(new(AssetAction.RecordManifestation,
                Id: "p1a-reactivated-relic-without-bond", CharacterId: A,
                ScopeId: "p1a-reactivated-scope-v2", DefinitionId: "p1a-relic-manifestation",
                DefinitionVersion: "v2"));
            Assert.False(noBondUse.Success);
            Assert.Equal("relic_consent_required", noBondUse.Error);
            Assert.True(noBondUse.Unchanged);
            Assert.True(noBondUse.NoReceipt);

            var explicitBond = await TryReactivationAsset(new(AssetAction.BindRelic,
                Id: "p1a-explicit-reactivation-bond", RelicId: "p1a-relic-origin", CharacterId: A,
                Form: "Forma", ManifestationIds: ["p1a-relic-manifestation"], Consent: true));
            Assert.True(explicitBond.Success, explicitBond.Error);
            var explicitUse = await TryReactivationAsset(new(AssetAction.RecordManifestation,
                Id: "p1a-explicit-reactivation-use", CharacterId: A,
                ScopeId: "p1a-reactivated-scope-v2", BondId: "p1a-explicit-reactivation-bond",
                DefinitionId: "p1a-relic-manifestation", DefinitionVersion: "v2"));
            Assert.True(explicitUse.Success, explicitUse.Error);
            var reactivationFinal = await ReadReactivation();
            Assert.Contains(reactivationFinal.Assets!.Instances ?? [], instance =>
                instance.Id == "p1a-explicit-reactivation-use" && instance.DefinitionVersion == "v2");
            Assert.False(AssetEngine.TechniqueAccess(reactivationFinal.Assets, "p1a-technique-origin", A));

            async Task<(Guid CommandId, bool Success, string? Error, bool Unchanged, bool NoReceipt)> TryImport(AssetCatalog incoming, string reason)
            {
                var before = await Read();
                var commandId = Guid.NewGuid();
                var command = new CampaignCommand(commandId, before.Revision, CampaignAction.Assets,
                    AssetChange: new(AssetAction.ImportCatalog, Reason: reason, Catalog: incoming));
                var result = await service.Execute(campaign, gm, command);
                var after = await Read();
                await using var tx = await store.Begin(campaign, default);
                var receipt = await tx.FindReceipt(gm.Id, commandId, default);
                return (commandId, result.IsSuccess, result.Error,
                    JsonSerializer.Serialize(before) == JsonSerializer.Serialize(after), receipt is null);
            }

            var identicalV1A = await TryImport(Catalog("v1", "V1/A"), "Reimportar conteúdo idêntico V1/A");
            Assert.True(identicalV1A.Success, identicalV1A.Error);
            var alteredV1B = await TryImport(Catalog("v1", "V1/B"), "Tentar adulterar V1/B");
            Assert.False(alteredV1B.Success);
            Assert.Equal("catalog_revision_conflict", alteredV1B.Error);
            Assert.True(alteredV1B.Unchanged);
            Assert.True(alteredV1B.NoReceipt);

            var scopeV1 = await TryAsset(new(AssetAction.StartScope, Id: "p1a-origin-scope-v1-after"));
            Assert.True(scopeV1.Success, scopeV1.Error);

            var unavailableTechniqueUse = await TryAsset(new(AssetAction.RecordManifestation, Id: "must-not-use-technique",
                CharacterId: A, ScopeId: "p1a-origin-scope-v1-after",
                DefinitionId: "p1a-technique-manifestation", DefinitionVersion: "v1"));
            Assert.False(unavailableTechniqueUse.Success);
            Assert.Equal("manifestation_access_denied", unavailableTechniqueUse.Error);
            Assert.True(unavailableTechniqueUse.Unchanged);
            Assert.True(unavailableTechniqueUse.NoReceipt);

            var unavailableRelicUse = await TryAsset(new(AssetAction.RecordManifestation, Id: "must-not-use-relic-before-source",
                CharacterId: A, ScopeId: "p1a-origin-scope-v1-after",
                DefinitionId: "p1a-relic-manifestation", DefinitionVersion: "v1"));
            Assert.False(unavailableRelicUse.Success);
            Assert.Equal("relic_consent_required", unavailableRelicUse.Error);
            Assert.True(unavailableRelicUse.Unchanged);
            Assert.True(unavailableRelicUse.NoReceipt);

            var bond = await TryAsset(new(AssetAction.BindRelic, Id: "p1a-origin-bond-restored",
                RelicId: "p1a-relic-origin", CharacterId: A, Form: "Forma",
                ManifestationIds: ["p1a-relic-manifestation"], Consent: true));
            Assert.True(bond.Success, bond.Error);

            var v1TechniqueUse = await TryAsset(new(AssetAction.RecordManifestation, Id: "p1a-origin-tech-v1-after",
                CharacterId: A, ScopeId: "p1a-origin-scope-v1-after",
                DefinitionId: "p1a-technique-manifestation", DefinitionVersion: "v1"));
            Assert.False(v1TechniqueUse.Success);
            Assert.Equal("manifestation_access_denied", v1TechniqueUse.Error);
            Assert.True(v1TechniqueUse.Unchanged);
            Assert.True(v1TechniqueUse.NoReceipt);

            var v1RelicUse = await TryAsset(new(AssetAction.RecordManifestation, Id: "p1a-origin-relic-v1-after",
                CharacterId: A, ScopeId: "p1a-origin-scope-v1-after", BondId: "p1a-origin-bond-restored",
                DefinitionId: "p1a-relic-manifestation", DefinitionVersion: "v1"));
            Assert.True(v1RelicUse.Success, v1RelicUse.Error);

            var v2 = await TryImport(Catalog("v2", "V2"), "Publicar V2 legítima sintética");
            Assert.True(v2.Success, v2.Error);

            var endV1 = await TryAsset(new(AssetAction.EndScope, Id: "p1a-origin-scope-v1-after"));
            Assert.True(endV1.Success, endV1.Error);
            var startV2 = await TryAsset(new(AssetAction.StartScope, Id: "p1a-origin-scope-v2-after"));
            Assert.True(startV2.Success, startV2.Error);

            var v2TechniqueUse = await TryAsset(new(AssetAction.RecordManifestation, Id: "p1a-origin-tech-v2",
                CharacterId: A, ScopeId: "p1a-origin-scope-v2-after",
                DefinitionId: "p1a-technique-manifestation", DefinitionVersion: "v2"));
            Assert.False(v2TechniqueUse.Success);
            Assert.Equal("manifestation_access_denied", v2TechniqueUse.Error);
            Assert.True(v2TechniqueUse.Unchanged);
            Assert.True(v2TechniqueUse.NoReceipt);

            var v2RelicUse = await TryAsset(new(AssetAction.RecordManifestation, Id: "p1a-origin-relic-v2",
                CharacterId: A, ScopeId: "p1a-origin-scope-v2-after", BondId: "p1a-origin-bond-restored",
                DefinitionId: "p1a-relic-manifestation", DefinitionVersion: "v2"));
            Assert.True(v2RelicUse.Success, v2RelicUse.Error);

            var final = await Read();
            Assert.Contains(final.Assets!.Instances ?? [], instance => instance.Id == "p1a-origin-relic-v1-after"
                && instance.DefinitionVersion == "v1");
            Assert.Contains(final.Assets.Instances ?? [], instance => instance.Id == "p1a-origin-relic-v2"
                && instance.DefinitionVersion == "v2");
            Assert.DoesNotContain(final.Assets.Instances ?? [], instance => instance.Id is "p1a-origin-tech-v1-after" or "p1a-origin-tech-v2");
            Assert.Contains(final.Assets.Scopes ?? [], scope => scope.Id == "p1a-origin-scope-v2-after"
                && scope.Pins.Contains(new DefinitionPin("p1a-technique-manifestation", "v2"))
                && scope.Pins.Contains(new DefinitionPin("p1a-relic-manifestation", "v2")));
            Assert.False(AssetEngine.TechniqueAccess(final.Assets, "p1a-technique-origin", A));
        }
    }


    private static (CampaignState State, Guid CharacterId, EnergyPolicy V1) P2AInitialized(bool allocationLocked = false)
    {
        var characterId = Guid.NewGuid();
        var sheet = SheetRules.Create();
        sheet = sheet with
        {
            Secrets = new(EnergyStock: 100000),
            CurrentEnergy = 10000,
            CurrentHp = 50,
            AllocationLocked = false,
            Attributes = sheet.Attributes.Select(a => a with { NaturalValue = 10, NaturalBudgetCost = 0 }).ToArray()
        };
        var state = new CampaignState(Guid.NewGuid(), "Fixture P2-A", 0, [],
            [new(characterId, "Ficha P2-A", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new());
        var v1 = new EnergyPolicy("p2a-policy", "Política P2-A", "v1", EnergyCategory.Conventional, 100,
            KnownToController: true, Source: "p2a-fixture", ManifestationId: "p2a-manifestation");
        var initialized = ResourceEngine.Apply(state, Guid.NewGuid(), characterId,
            new(ResourceAction.Initialize, Configuration: new(ControlLevel: 4, Policies: [v1]), Reason: "Fixture P2-A"));
        Assert.True(initialized.IsSuccess, initialized.Error);
        // ResourceEngine is pure; CampaignService increments Revision on each committed command.
        state = initialized.Value! with { Revision = checked(state.Revision + 1) };
        if (allocationLocked)
            state = state with
            {
                Characters = state.Characters.Select(c => c.Id == characterId
                ? c with { Sheet = c.Sheet! with { AllocationLocked = true } } : c).ToList()
            };
        return (state, characterId, v1);
    }

    private static CampaignState P2AApply(CampaignState state, Guid characterId, ResourceChange change)
    {
        var result = ResourceEngine.Apply(state, Guid.NewGuid(), characterId, change);
        Assert.True(result.IsSuccess, result.Error);
        // Model the successful CampaignService commit; the rules engine itself does not advance it.
        return result.Value! with { Revision = checked(state.Revision + 1) };
    }

    [Fact]
    public void RemovedV1CannotBeReintroducedWithChangedCost()
    {
        var (state, characterId, v1) = P2AInitialized();
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: []), Reason: "Remover V1"));
        var recordedV1 = Assert.Single(state.EnergyPolicyRevisionHistory!);
        Assert.Equal(1L, recordedV1.EarliestKnownAtRevision);
        Assert.False(recordedV1.Policy.KnownToController);
        var before = JsonSerializer.Serialize(state);
        var changed = ResourceEngine.Apply(state, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1 with { ReferenceCost = 101 }]), Reason: "Reintrodução adulterada"));
        Assert.Equal("catalog_revision_conflict", changed.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void V1CannotBeReintroducedWithChangedCostAfterV2()
    {
        var (state, characterId, v1) = P2AInitialized();
        var v2 = v1 with { Version = "v2", ReferenceCost = 120 };
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v2]), Reason: "Publicar V2"));
        var before = JsonSerializer.Serialize(state);
        var changedV1 = ResourceEngine.Apply(state, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1 with { ReferenceCost = 101 }]), Reason: "Reintrodução V1 adulterada após V2"));
        Assert.Equal("catalog_revision_conflict", changedV1.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void LockedEncounterStillBlocksPolicyRevision()
    {
        // CombatTurns sets this exact sheet flag while an encounter holds allocation locked.
        var (state, characterId, v1) = P2AInitialized(allocationLocked: true);
        var before = JsonSerializer.Serialize(state);
        var changed = ResourceEngine.Apply(state, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1 with { Version = "v2", ReferenceCost = 120 }]), Reason: "Tentativa durante bloqueio"));
        Assert.Equal("energy_policy_revision_locked", changed.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void MaintenancePinAndOverloadSurvivePolicyRevision()
    {
        var (state, characterId, v1) = P2AInitialized();
        var maintenance = v1 with { Id = "p2a-maintenance", Name = "Manutenção P2-A", Maintenance = true };
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1, maintenance]), Reason: "Configurar manutenção"));
        state = P2AApply(state, characterId, new(ResourceAction.Pay, PolicyIds: [v1.Id], Reason: "Uso de fixture"));
        var beforeRevision = state.Characters.Single(c => c.Id == characterId).Sheet!;
        Assert.Contains(beforeRevision.Resources!.PolicyBindings!, binding => binding.PolicyId == v1.Id
            && binding.ManifestationId == EnergyRules.Manifestation(v1));
        Assert.Contains(state.EnergyPolicyRevisionHistory!, revision => revision.CharacterId == characterId
            && revision.Policy.Id == v1.Id && revision.Policy.Version == v1.Version);
        Assert.Equal(1, EnergyRules.OverloadFor(beforeRevision.Resources!, v1));
        state = P2AApply(state, characterId, new(ResourceAction.RegisterTimedEffect,
            Effect: new("p2a-maintenance", characterId, TimedEffectKind.Maintenance, 100, 10, 10, maintenance.Id, Source: "p2a-fixture"),
            Reason: "Fixar manutenção"));
        var v2 = v1 with { Version = "v2", ReferenceCost = 120 };
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v2]), Reason: "Publicar V2"));
        var sheet = state.Characters.Single(c => c.Id == characterId).Sheet!;
        Assert.Equal(maintenance, Assert.Single(state.Timeline!.Effects!).PinnedPolicy!);
        Assert.Equal(1, EnergyRules.OverloadFor(sheet.Resources!, v2));
        Assert.Contains(new EnergyPolicyBinding(v1.Id, EnergyRules.Manifestation(v1)), sheet.Resources!.PolicyBindings!);
        Assert.Contains(new EnergyPolicyBinding(maintenance.Id, EnergyRules.Manifestation(maintenance)), sheet.Resources.PolicyBindings!);
    }

    [Fact]
    public void IdenticalRestoreVisibilityAndV2RemainAllowed()
    {
        var (saved, characterId, v1) = P2AInitialized();
        var state = P2AApply(saved, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1 with { KnownToController = false }]), Reason: "Corrigir visibilidade"));
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: []), Reason: "Remover V1"));
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1]), Reason: "Reimportação idêntica"));
        var v2 = v1 with { Version = "v2", ReferenceCost = 120, KnownToController = false };
        state = P2AApply(state, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v2]), Reason: "Publicar V2"));

        var restored = TableRules.Restore(state, saved, Guid.NewGuid(), [], "Correção legítima de gameplay");
        var active = Assert.Single(restored.Characters.Single(c => c.Id == characterId).Sheet!.Resources!.Policies!);
        Assert.Equal("v1", active.Version);
        Assert.True(active.KnownToController);
        Assert.Contains(restored.EnergyPolicyRevisionHistory!, revision => revision.CharacterId == characterId
            && revision.Policy.Id == v1.Id && revision.Policy.Version == "v1");
        Assert.Contains(restored.EnergyPolicyRevisionHistory!, revision => revision.CharacterId == characterId
            && revision.Policy.Id == v2.Id && revision.Policy.Version == "v2");
        Assert.DoesNotContain(restored.Characters.Single(c => c.Id == characterId).Sheet!.Resources!.Policies!, p => p.Version == "v2");

        var reactivatedV2 = ResourceEngine.Apply(restored, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v2]), Reason: "Reativar V2 explicitamente"));
        Assert.True(reactivatedV2.IsSuccess, reactivatedV2.Error);
        var playerId = Guid.NewGuid();
        var projectedState = reactivatedV2.Value! with
        {
            Members = [new(Guid.NewGuid(), CampaignRole.GameMaster), new(playerId, CampaignRole.Player)],
            Access = [new(characterId, playerId, true)],
            Characters = reactivatedV2.Value!.Characters.Select(c => c.Id == characterId
                ? c with { CampaignVisible = true } : c).ToList()
        };
        var projected = JsonSerializer.Serialize(AccessPolicy.Project(projectedState, playerId));
        Assert.DoesNotContain("EnergyPolicyRevisionHistory", projected);
        Assert.DoesNotContain("p2a-policy", projected);
    }

    [Fact]
    public void RestorePreservesHistoryWhenCheckpointHasNoResourceState()
    {
        var (current, characterId, v1) = P2AInitialized();
        var saved = current with
        {
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null,
            Characters = current.Characters.Select(c => c.Id == characterId
                ? c with { Sheet = c.Sheet! with { Resources = null, CurrentEnergy = 0 } } : c).ToList()
        };
        var restored = TableRules.Restore(current, saved, Guid.NewGuid(), [], "Restaurar checkpoint anterior à inicialização de Energy");
        Assert.Null(restored.Characters.Single(c => c.Id == characterId).Sheet!.Resources);
        Assert.Contains(restored.EnergyPolicyRevisionHistory!, revision => revision.CharacterId == characterId
            && revision.Policy.Id == v1.Id && revision.Policy.Version == "v1");
        Assert.Contains(restored.EnergyPolicyIdentityBindings!, identity => identity.CharacterId == characterId
            && identity.PolicyId == v1.Id && identity.ManifestationId == EnergyRules.Manifestation(v1));

        var initialized = ResourceEngine.Apply(restored, Guid.NewGuid(), characterId, new(ResourceAction.Initialize,
            Configuration: new(ControlLevel: 4, Policies: [v1]), Reason: "Reinicializar V1 idêntica"));
        Assert.True(initialized.IsSuccess, initialized.Error);
        var changed = ResourceEngine.Apply(initialized.Value!, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1 with { ReferenceCost = 101 }]), Reason: "Adulterar V1 preservada"));
        Assert.Equal("catalog_revision_conflict", changed.Error);
    }

    [Fact]
    public void ContextualBindingAllowsFirstObservedPublicationAndObservedV1AllowsV2()
    {
        var (state, characterId, v1) = P2AInitialized();
        var sheet = state.Characters.Single(c => c.Id == characterId).Sheet!;
        var contextual = v1 with { Id = "p2a-contextual" };
        var contextualSheet = sheet with { Resources = sheet.Resources! with { Policies = [], PolicyBindings = [] } };
        var payment = EnergyRules.Pay(contextualSheet, [contextual], false, 0);
        Assert.True(payment.IsSuccess, payment.Error);
        var legacySheet = payment.Value!.Sheet;
        Assert.Contains(new EnergyPolicyBinding(contextual.Id, EnergyRules.Manifestation(contextual)), legacySheet.Resources!.PolicyBindings!);
        Assert.Empty(legacySheet.Resources!.Policies!);
        var unresolvedLegacy = state with
        {
            Revision = 7,
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null,
            Characters = state.Characters.Select(c => c.Id == characterId ? c with { Sheet = legacySheet } : c).ToList()
        };
        var before = JsonSerializer.Serialize(unresolvedLegacy);
        var conflicting = ResourceEngine.Apply(unresolvedLegacy, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [contextual with { Version = "v2", ManifestationId = "other" }]), Reason: "Vínculo incompatível"));
        Assert.Equal("manifestation_identity_immutable", conflicting.Error);
        Assert.Equal(before, JsonSerializer.Serialize(unresolvedLegacy));

        var explicitPolicy = contextual with { Version = "v2", ReferenceCost = 101 };
        var published = P2AApply(unresolvedLegacy, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [explicitPolicy]), Reason: "Primeira publicação observada"));
        var recorded = Assert.Single(published.EnergyPolicyRevisionHistory!);
        Assert.Equal(explicitPolicy with { KnownToController = false }, recorded.Policy);
        Assert.Equal(unresolvedLegacy.Revision + 1, recorded.EarliestKnownAtRevision);
        Assert.Equal(1, EnergyRules.OverloadFor(legacySheet.Resources!, contextual));
        Assert.Equal(EnergyRules.OverloadFor(legacySheet.Resources!, contextual),
            EnergyRules.OverloadFor(published.Characters.Single().Sheet!.Resources!, explicitPolicy));
        Assert.Equal(before, JsonSerializer.Serialize(unresolvedLegacy));
        var removed = P2AApply(published, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: []), Reason: "Remover publicação observada"));
        var rejected = ResourceEngine.Apply(removed, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [explicitPolicy with { ReferenceCost = 102 }]), Reason: "Adulterar publicação observada"));
        Assert.Equal("catalog_revision_conflict", rejected.Error);
        var reintroduced = P2AApply(removed, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [explicitPolicy]), Reason: "Reintrodução idêntica"));
        Assert.Equal(recorded, Assert.Single(reintroduced.EnergyPolicyRevisionHistory!));

        // A binding alone never establishes V1. Here V1 is still active in an exact snapshot,
        // so Observe records that definition at the snapshot revision and legitimate V2 follows.
        var observedLegacy = state with
        {
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null
        };
        var paid = P2AApply(observedLegacy, characterId,
            new(ResourceAction.Pay, PolicyIds: [v1.Id], Reason: "Observar definição ativa em estado legado"));
        var observedV1 = Assert.Single(paid.EnergyPolicyRevisionHistory!, revision =>
            revision.CharacterId == characterId && revision.Policy.Id == v1.Id && revision.Policy.Version == v1.Version);
        Assert.Equal(observedLegacy.Revision, observedV1.EarliestKnownAtRevision);
        Assert.Equal(v1 with { KnownToController = false }, observedV1.Policy);

        var v2 = v1 with { Version = "v2", ReferenceCost = 120 };
        var publishedV2 = P2AApply(paid, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v2]), Reason: "Publicar V2 após V1 observada"));
        Assert.Contains(publishedV2.EnergyPolicyRevisionHistory!, revision =>
            revision.CharacterId == characterId && revision.Policy.Id == v2.Id && revision.Policy.Version == "v2"
            && revision.EarliestKnownAtRevision == paid.Revision + 1);
    }

    [Fact]
    public void RestoreResolvesLegacyIdentityOnlyFromExactSavedDefinition()
    {
        var (state, characterId, v1) = P2AInitialized();
        var saved = state with { EnergyPolicyRevisionHistory = null, EnergyPolicyIdentityBindings = null };
        var legacyCurrent = state with
        {
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null,
            Characters = state.Characters.Select(c => c.Id == characterId
                ? c with { Sheet = c.Sheet! with { Resources = c.Sheet!.Resources! with { Policies = [] } } } : c).ToList()
        };
        var restored = TableRules.Restore(legacyCurrent, saved, Guid.NewGuid(), [], "Recuperar definição exata do checkpoint");
        var known = Assert.Single(restored.EnergyPolicyRevisionHistory!);
        Assert.Equal(v1.Id, known.Policy.Id);
        Assert.Equal("v1", known.Policy.Version);
        Assert.Equal(saved.Revision, known.EarliestKnownAtRevision);

        // A checkpoint is exact earlier evidence and may correct a later observation boundary.
        var laterCurrent = state with
        {
            Revision = 5,
            EnergyPolicyRevisionHistory = [new(characterId, v1 with { KnownToController = false }, 5)],
            EnergyPolicyIdentityBindings = [new(characterId, v1.Id, EnergyRules.Manifestation(v1))],
            Characters = state.Characters.Select(c => c.Id == characterId
                ? c with { Sheet = c.Sheet! with { Resources = c.Sheet!.Resources! with { Policies = [] } } } : c).ToList()
        };
        var backdated = TableRules.Restore(laterCurrent, saved, Guid.NewGuid(), [], "Checkpoint exato anterior à observação posterior");
        Assert.Equal(saved.Revision, Assert.Single(backdated.EnergyPolicyRevisionHistory!).EarliestKnownAtRevision);

        var identical = ResourceEngine.Apply(restored, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1]), Reason: "Reimportar definição provada pelo checkpoint"));
        Assert.True(identical.IsSuccess, identical.Error);
        var changed = ResourceEngine.Apply(identical.Value!, Guid.NewGuid(), characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1 with { ReferenceCost = 101 }]), Reason: "Tentar adulterar definição recuperada"));
        Assert.Equal("catalog_revision_conflict", changed.Error);
    }

    [Fact]
    public void RestoreWithoutEnergyEvidenceAllowsEmptyLegacyCharacter()
    {
        var (state, _, _) = P2AInitialized();
        var character = state.Characters.Single();
        var legacy = state with
        {
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null,
            Characters = [character with { Id = Guid.Empty, Sheet = character.Sheet! with { Resources = null } }]
        };
        var restored = TableRules.Restore(legacy, legacy, Guid.NewGuid(), [], "Checkpoint sem dados de energia");
        Assert.Null(restored.Characters.Single().Sheet!.Resources);
        Assert.Null(restored.EnergyPolicyRevisionHistory);
        Assert.Null(restored.EnergyPolicyIdentityBindings);
        Assert.Equal(JsonSerializer.Serialize(legacy.Characters), JsonSerializer.Serialize(restored.Characters));

        var resourceSheet = character.Sheet! with { Resources = character.Sheet!.Resources! with { Policies = [], PolicyBindings = [] } };
        var empty = legacy with { Characters = [character with { Id = Guid.Empty, Sheet = resourceSheet }] };
        var restoredEmpty = TableRules.Restore(empty, empty, Guid.NewGuid(), [], "Checkpoint sem identidade energética");
        Assert.Empty(restoredEmpty.Characters.Single().Sheet!.Resources!.PolicyBindings!);
        Assert.Null(restoredEmpty.EnergyPolicyRevisionHistory);
        Assert.Null(restoredEmpty.EnergyPolicyIdentityBindings);
        Assert.Equal(JsonSerializer.Serialize(empty.Characters), JsonSerializer.Serialize(restoredEmpty.Characters));
    }

    [Fact]
    public void RestoreAndPublicationRejectEmptyCharacterWithEnergyEvidence()
    {
        var (state, _, v1) = P2AInitialized();
        var character = state.Characters.Single();
        var sheet = character.Sheet!;
        var empty = state with
        {
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null,
            Characters = [character with { Id = Guid.Empty, Sheet = sheet with { Resources = sheet.Resources! with { Policies = [], PolicyBindings = [] } } }]
        };
        var bindingOnly = empty with
        {
            Characters = [character with { Id = Guid.Empty, Sheet = sheet with { Resources = sheet.Resources! with { Policies = [] } } }]
        };
        var policyOnly = empty with
        {
            Characters = [character with { Id = Guid.Empty, Sheet = sheet with { Resources = sheet.Resources! with { PolicyBindings = [] } } }]
        };
        var invalidHistory = empty with { EnergyPolicyRevisionHistory = [new(Guid.Empty, v1 with { KnownToController = false }, 1)] };
        var invalidIdentity = empty with { EnergyPolicyIdentityBindings = [new(Guid.Empty, v1.Id, EnergyRules.Manifestation(v1))] };
        foreach (var invalid in new[] { bindingOnly, policyOnly, invalidHistory, invalidIdentity })
        {
            var before = JsonSerializer.Serialize(invalid);
            Assert.Equal("invalid_energy_policy_history", Assert.Throws<InvalidOperationException>(() =>
                TableRules.Restore(empty, invalid, Guid.NewGuid(), [], "Checkpoint inválido")).Message);
            Assert.Equal("invalid_energy_policy_history", Assert.Throws<InvalidOperationException>(() =>
                TableRules.Restore(invalid, empty, Guid.NewGuid(), [], "Estado atual inválido")).Message);
            Assert.Equal(before, JsonSerializer.Serialize(invalid));
        }
        var beforePublication = JsonSerializer.Serialize(empty);
        var publication = ResourceEngine.Apply(empty, Guid.NewGuid(), Guid.Empty, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: [v1]), Reason: "Publicação sem identidade"));
        Assert.Equal("invalid_energy_policy_history", publication.Error);
        Assert.Equal(beforePublication, JsonSerializer.Serialize(empty));
    }

    [Fact]
    public void RestoreRejectsConflictingExactPolicySnapshotWithoutMutation()
    {
        var (saved, characterId, v1) = P2AInitialized();
        var current = P2AApply(saved, characterId, new(ResourceAction.Configure,
            Configuration: new(ControlLevel: 4, Policies: []), Reason: "Remover V1 comprovada"));
        var character = saved.Characters.Single();
        var sheet = character.Sheet!;
        var forged = saved with
        {
            EnergyPolicyRevisionHistory = null,
            EnergyPolicyIdentityBindings = null,
            Characters = [character with { Sheet = sheet with { Resources = sheet.Resources! with { Policies = [v1 with { ReferenceCost = 101 }] } } }]
        };
        var before = JsonSerializer.Serialize(current);
        var savedBefore = JsonSerializer.Serialize(forged);
        Assert.Equal("catalog_revision_conflict", Assert.Throws<InvalidOperationException>(() =>
            TableRules.Restore(current, forged, Guid.NewGuid(), [], "Checkpoint divergente")).Message);
        Assert.Equal(before, JsonSerializer.Serialize(current));
        Assert.Equal(savedBefore, JsonSerializer.Serialize(forged));
    }

    [PostgresFact]
    public async Task PostgresHistorySurvivesReconnectReplayAndConcurrentPublication()
    {
        var connectionString = Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!;
        // The dedicated QA UTF8 database is already provisioned by the test environment.
        // This test exercises campaign data only; it must never run schema migrations.
        await using var db = NpgsqlDataSource.Create(connectionString);
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"p2a-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético P2-A", $"P2A-{Guid.NewGuid():N}");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture P2-A PostgreSQL", default);
        async Task<CampaignState> Read()
        {
            await using var tx = await store.Begin(campaign, default);
            return tx.State;
        }
        async Task Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null, ResourceChange? resource = null)
        {
            var state = await Read();
            var command = new CampaignCommand(Guid.NewGuid(), state.Revision, action, Name: "Fixture P2-A",
                TargetId: target, SheetChange: sheet, ResourceChange: resource);
            var result = await service.Execute(campaign, gm, command);
            Assert.True(result.IsSuccess, result.Error);
        }
        var characterId = (await service.Execute(campaign, gm,
            new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateCharacter, Name: "Ficha P2-A"))).Value!.CreatedId!.Value;
        await Execute(CampaignAction.ChangeSheet, characterId, new(SheetAction.Initialize));
        var attributes = SheetRules.Create().Attributes.Select(a => a with { NaturalValue = 10, NaturalBudgetCost = 0 }).ToArray();
        await Execute(CampaignAction.ChangeSheet, characterId,
            new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Attributes: attributes, Reason: "Fixture P2-A"));
        await Execute(CampaignAction.ChangeSheet, characterId,
            new(SheetAction.SetResourceSnapshot, CurrentHp: 50, CurrentEnergy: 10000, Reason: "Fixture P2-A"));
        var v1 = new EnergyPolicy("p2a-policy", "Política P2-A", "v1", EnergyCategory.Conventional, 100,
            KnownToController: true, Source: "p2a-fixture", ManifestationId: "p2a-manifestation");
        await Execute(CampaignAction.Resources, characterId,
            resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 4, Policies: [v1]), Reason: "Configurar V1"));
        await Execute(CampaignAction.Resources, characterId,
            resource: new(ResourceAction.Configure, Configuration: new(ControlLevel: 4, Policies: []), Reason: "Remover V1"));

        await using var reconnectDb = NpgsqlDataSource.Create(connectionString);
        var reconnectStore = new CampaignStore(reconnectDb);
        var reconnectService = new CampaignService(reconnectStore, new Codec(), TimeProvider.System);
        async Task<CampaignState> Reload()
        {
            await using var tx = await reconnectStore.Begin(campaign, default);
            return tx.State;
        }
        async Task<(long Events, long Receipts)> ReconnectedCounts(Guid commandId)
        {
            await using var query = reconnectDb.CreateCommand(
                "SELECT (SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2), " +
                "(SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2)");
            query.Parameters.AddWithValue(campaign);
            query.Parameters.AddWithValue(commandId);
            await using var reader = await query.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            return (reader.GetInt64(0), reader.GetInt64(1));
        }
        var removed = await Reload();
        Assert.Contains(removed.EnergyPolicyRevisionHistory!, revision => revision.CharacterId == characterId
            && revision.Policy.Id == v1.Id && revision.Policy.Version == "v1");
        var tamperedV1 = new CampaignCommand(Guid.NewGuid(), removed.Revision, CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Configure, Configuration: new(ControlLevel: 4,
                Policies: [v1 with { ReferenceCost = 101 }]), Reason: "Reintrodução V1 adulterada"));
        var beforeRejectedV1 = JsonSerializer.Serialize(removed);
        Assert.Equal("catalog_revision_conflict", (await reconnectService.Execute(campaign, gm, tamperedV1)).Error);
        Assert.Equal(beforeRejectedV1, JsonSerializer.Serialize(await Reload()));
        Assert.Equal((0L, 0L), await ReconnectedCounts(tamperedV1.CommandId));

        var baseState = await Reload();
        var v2A = v1 with { Version = "v2", ReferenceCost = 120 };
        var v2B = v1 with { Version = "v2", ReferenceCost = 130 };
        var commandA = new CampaignCommand(Guid.NewGuid(), baseState.Revision, CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Configure, Configuration: new(ControlLevel: 4, Policies: [v2A]), Reason: "Publicação concorrente A"));
        var commandB = new CampaignCommand(Guid.NewGuid(), baseState.Revision, CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Configure, Configuration: new(ControlLevel: 4, Policies: [v2B]), Reason: "Publicação concorrente B"));
        var results = await Task.WhenAll(reconnectService.Execute(campaign, gm, commandA),
            reconnectService.Execute(campaign, gm, commandB));
        Assert.Single(results, result => result.IsSuccess);
        Assert.Single(results, result => result.Error == "stale_revision");
        var winnerIndex = results[0].IsSuccess ? 0 : 1;
        var winnerCommand = winnerIndex == 0 ? commandA : commandB;
        var loserCommand = winnerIndex == 0 ? commandB : commandA;
        var winnerPolicy = winnerIndex == 0 ? v2A : v2B;
        var loserPolicy = winnerIndex == 0 ? v2B : v2A;
        var winnerResult = results[winnerIndex];
        Assert.Equal((1L, 1L), await ReconnectedCounts(winnerCommand.CommandId));
        Assert.Equal((0L, 0L), await ReconnectedCounts(loserCommand.CommandId));

        var published = await Reload();
        var recordedV2 = Assert.Single(published.EnergyPolicyRevisionHistory!, revision =>
            revision.CharacterId == characterId && revision.Policy.Id == v1.Id && revision.Policy.Version == "v2");
        Assert.Equal(winnerPolicy with { KnownToController = false }, recordedV2.Policy);
        var beforeReplay = JsonSerializer.Serialize(published);
        var replay = await reconnectService.Execute(campaign, gm, winnerCommand);
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(winnerResult.Value), JsonSerializer.Serialize(replay.Value));
        Assert.Equal(beforeReplay, JsonSerializer.Serialize(await Reload()));
        Assert.Equal((1L, 1L), await ReconnectedCounts(winnerCommand.CommandId));

        var tamperedV2 = new CampaignCommand(Guid.NewGuid(), (await Reload()).Revision, CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Configure, Configuration: new(ControlLevel: 4, Policies: [loserPolicy]), Reason: "Publicação V2 divergente"));
        var beforeRejectedV2 = JsonSerializer.Serialize(await Reload());
        Assert.Equal("catalog_revision_conflict", (await reconnectService.Execute(campaign, gm, tamperedV2)).Error);
        Assert.Equal(beforeRejectedV2, JsonSerializer.Serialize(await Reload()));
        Assert.Equal((0L, 0L), await ReconnectedCounts(tamperedV2.CommandId));

        var pause = new CampaignCommand(Guid.NewGuid(), (await Reload()).Revision, CampaignAction.Table,
            TableChange: new(TableAction.Pause, "Pausar para correção P2-A"));
        var pausePreview = await reconnectService.PreviewTable(campaign, gm, pause);
        Assert.True(pausePreview.IsSuccess, pausePreview.Error);
        var confirmedPause = pause with { TableChange = pause.TableChange! with { Approval = pausePreview.Value!.Approval } };
        var paused = await reconnectService.Execute(campaign, gm, confirmedPause);
        Assert.True(paused.IsSuccess, paused.Error);
        var checkpoint = new CampaignCommand(Guid.NewGuid(), (await Reload()).Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Restaurar catálogo ativo vazio", CheckpointRevision: removed.Revision));
        var beforePreview = JsonSerializer.Serialize(await Reload());
        var preview = await reconnectService.PreviewTable(campaign, gm, checkpoint);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(beforePreview, JsonSerializer.Serialize(await Reload()));
        var correction = checkpoint with { TableChange = checkpoint.TableChange! with { Approval = preview.Value!.Approval } };
        var corrected = await reconnectService.Execute(campaign, gm, correction);
        Assert.True(corrected.IsSuccess, corrected.Error);
        var afterCorrection = await Reload();
        Assert.Empty(afterCorrection.Characters.Single(c => c.Id == characterId).Sheet!.Resources!.Policies!);
        Assert.Contains(afterCorrection.EnergyPolicyRevisionHistory!, revision => revision.CharacterId == characterId
            && revision.Policy == (winnerPolicy with { KnownToController = false }));
        Assert.Equal((1L, 1L), await ReconnectedCounts(correction.CommandId));
        var correctionReplay = await reconnectService.Execute(campaign, gm, correction);
        Assert.True(correctionReplay.IsSuccess, correctionReplay.Error);
        Assert.Equal(JsonSerializer.Serialize(corrected.Value), JsonSerializer.Serialize(correctionReplay.Value));
        Assert.Equal(JsonSerializer.Serialize(afterCorrection), JsonSerializer.Serialize(await Reload()));
        Assert.Equal((1L, 1L), await ReconnectedCounts(correction.CommandId));

        var afterUndoConflict = tamperedV2 with { CommandId = Guid.NewGuid(), ExpectedRevision = afterCorrection.Revision };
        Assert.Equal("catalog_revision_conflict", (await reconnectService.Execute(campaign, gm, afterUndoConflict)).Error);
        Assert.Equal(JsonSerializer.Serialize(afterCorrection), JsonSerializer.Serialize(await Reload()));
        Assert.Equal((0L, 0L), await ReconnectedCounts(afterUndoConflict.CommandId));
        var afterUndoIdentical = winnerCommand with { CommandId = Guid.NewGuid(), ExpectedRevision = afterCorrection.Revision };
        var republished = await reconnectService.Execute(campaign, gm, afterUndoIdentical);
        Assert.True(republished.IsSuccess, republished.Error);
        Assert.Equal((1L, 1L), await ReconnectedCounts(afterUndoIdentical.CommandId));
        Assert.Equal(winnerPolicy, Assert.Single((await Reload()).Characters.Single(c => c.Id == characterId).Sheet!.Resources!.Policies!));
    }

}
