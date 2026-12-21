using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed partial class L11QaCatalogTests
{
    private static TalentDefinition Hf1Talent(string version = "v1") => Talent(version) with { Effects = [new(TalentEffectKind.StrahlProjection, "Fixture HF1", 2)] };

    private static async Task<CampaignCommand> ApprovedTable(Fixture f, TableChange change)
    {
        var command = new CampaignCommand(Guid.NewGuid(), (await f.Read()).Revision, CampaignAction.Table, TableChange: change);
        var before = JsonSerializer.Serialize(await f.Read());
        var preview = await f.Service.PreviewTable(f.Id, f.Gm, command);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(before, JsonSerializer.Serialize(await f.Read()));
        return command with { TableChange = change with { Approval = preview.Value!.Approval } };
    }

    private static async Task<Guid> InitializedCharacter(Fixture f)
    {
        var character = (await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture HF1"))).CreatedId!.Value;
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.Initialize)));
        return character;
    }

    private static CampaignCommand GameplayModifier(Guid character) => new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character,
        SheetChange: new(SheetAction.AddModifier, Modifier: new("hf1", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 1), Reason: "Fixture HF1"));

    private static async Task AssertRejectedWithoutMutation(Fixture f, CampaignCommand command, string error)
    {
        command = command with { ExpectedRevision = (await f.Read()).Revision };
        var before = JsonSerializer.Serialize(await f.Read());
        Assert.Equal(error, (await f.Service.Execute(f.Id, f.Gm, command)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await f.Read()));
        await f.AssertNoReceipt(command.CommandId);
    }

    [PostgresFact]
    public async Task PublishedRevisionIsAnAdministrativeBarrierEvenWhenEarlierCheckpointExists()
    {
        await using var f = await Create(); var player = await f.Player();
        var character = await InitializedCharacter(f);
        await f.Execute(Import(Hf1Talent()));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.AuthorizeTalentExecutor, TalentPin: new("qa-talent", "v1"), Reason: "Fixture HF1"));
        var checkpointRevision = (await f.Read()).Revision;
        await f.Execute(GameplayModifier(character));
        await f.Execute(Import(Hf1Talent("v2")));
        await f.Execute(await ApprovedTable(f, new(TableAction.Pause, "Fixture HF1")));
        var saved = await f.Checkpoint(checkpointRevision);
        Assert.NotNull(saved); Assert.Equal(checkpointRevision, saved.Revision);
        Assert.True(TableRules.SafeBoundary(saved)); Assert.Equal("v1", Assert.Single(saved.TalentCatalog!).Version);
        var before = await f.Read(); Assert.True(before.Table!.Paused); Assert.True(TableRules.SafeBoundary(before));
        Assert.Contains(before.Audit, a => a.Sequence > checkpointRevision && a.Action == "ImportTalents");
        var listing = await f.Service.TableCheckpoints(f.Id, f.Gm);
        Assert.True(listing.IsSuccess, listing.Error); Assert.DoesNotContain(listing.Value!, c => c.Revision == checkpointRevision);
        Assert.Equal("forbidden", (await f.Service.TableCheckpoints(f.Id, player)).Error);
        var correction = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Fixture HF1", CheckpointRevision: checkpointRevision));
        Assert.Equal("correction_barrier", (await f.Service.PreviewTable(f.Id, f.Gm, correction)).Error);
        await AssertRejectedWithoutMutation(f, correction, "correction_barrier");
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await f.Read()));
        await AssertRejectedWithoutMutation(f, Import(Hf1Talent("v2") with { Description = "Adulterada" }), "catalog_revision_conflict");
        await f.Execute(Import(Hf1Talent("v2")));
        var after = await f.Read();
        Assert.Equal(JsonSerializer.Serialize(before.TalentCatalog), JsonSerializer.Serialize(after.TalentCatalog));
        Assert.Equal(JsonSerializer.Serialize(before.TalentRevisionHistory), JsonSerializer.Serialize(after.TalentRevisionHistory));
        Assert.Equal(JsonSerializer.Serialize(before.TalentExecutorAuthorizations), JsonSerializer.Serialize(after.TalentExecutorAuthorizations));
    }

    [PostgresFact]
    public async Task PermittedCorrectionPreservesPublishedRevisionsAndArchivedConflictAfterReconnect()
    {
        await using var f = await Create(); var player = await f.Player();
        var character = await InitializedCharacter(f);
        var v2 = Hf1Talent("v2") with { Public = false, Source = "HF1_PRIVATE_REVISION" };
        await f.Execute(Import(Hf1Talent())); await f.Execute(Import(v2));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.AuthorizeTalentExecutor, TalentPin: new(v2.Id, v2.Version), Reason: "Fixture HF1"));
        var published = await f.Read(); var checkpointRevision = published.Revision;
        var gameplay = GameplayModifier(character); await f.Execute(gameplay);
        Assert.Contains((await f.Read()).Characters.Single().Sheet!.Modifiers, m => m.Id == "hf1");
        await f.Execute(await ApprovedTable(f, new(TableAction.Pause, "Fixture HF1")));
        Assert.NotNull(await f.Checkpoint(checkpointRevision));
        Assert.Contains((await f.Service.TableCheckpoints(f.Id, f.Gm)).Value!, c => c.Revision == checkpointRevision);
        var correction = await ApprovedTable(f, new(TableAction.Correct, "Fixture HF1", CheckpointRevision: checkpointRevision));
        Assert.Equal("forbidden", (await f.Service.PreviewTable(f.Id, player, correction)).Error);
        var before = await f.Read();
        await using (var failingDb = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!))
        {
            await using (var fail = failingDb.CreateCommand($"ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_hf1_reject CHECK(campaign_id <> '{f.Id}') NOT VALID")) await fail.ExecuteNonQueryAsync();
            try
            {
                await Assert.ThrowsAsync<PostgresException>(() => f.Service.Execute(f.Id, f.Gm, correction));
                Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await f.Read()));
                await f.AssertNoReceipt(correction.CommandId);
            }
            finally
            {
                await using var remove = failingDb.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_hf1_reject"); await remove.ExecuteNonQueryAsync();
            }
        }
        await f.Execute(correction);
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var store = new CampaignStore(db); var reconnected = new CampaignService(store, new Codec(), TimeProvider.System);
        async Task<CampaignState> Reload() { await using var tx = await store.Begin(f.Id, default); return tx.State; }
        var restored = await Reload();
        Assert.Equal(before.Revision + 1, restored.Revision);
        Assert.Equal(JsonSerializer.Serialize(published.Characters.Single().Sheet), JsonSerializer.Serialize(restored.Characters.Single().Sheet));
        Assert.Equal(JsonSerializer.Serialize(published.TalentCatalog), JsonSerializer.Serialize(restored.TalentCatalog));
        Assert.Equal(JsonSerializer.Serialize(published.TalentRevisionHistory), JsonSerializer.Serialize(restored.TalentRevisionHistory));
        Assert.Equal(JsonSerializer.Serialize(published.TalentExecutorAuthorizations), JsonSerializer.Serialize(restored.TalentExecutorAuthorizations));
        Assert.Equal(published.TalentRevisionHistoryIncomplete, restored.TalentRevisionHistoryIncomplete);
        Assert.Equal(JsonSerializer.Serialize(before.Audit), JsonSerializer.Serialize(restored.Audit.Take(before.Audit.Count).ToArray()));
        Assert.Equal("Table.Correct", restored.Audit[^1].Action);
        Assert.Contains(gameplay.CommandId, Assert.Single(restored.Table!.Corrections!).InvalidatedCommands);
        Assert.True((await reconnected.Execute(f.Id, f.Gm, correction)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(restored), JsonSerializer.Serialize(await Reload()));
        await using (var tx = await store.Begin(f.Id, default))
        {
            Assert.NotNull(await tx.FindReceipt(f.Gm.Id, gameplay.CommandId, default));
            Assert.NotNull(await tx.FindReceipt(f.Gm.Id, correction.CommandId, default));
        }
        var v3 = v2 with { Version = "v3" };
        Assert.True((await reconnected.Execute(f.Id, f.Gm, Import(v3) with { ExpectedRevision = restored.Revision })).IsSuccess);
        var archived = await Reload();
        Assert.Equal(JsonSerializer.Serialize(v2), JsonSerializer.Serialize(archived.TalentRevisionHistory!.Single(t => t.Version == "v2")));
        Assert.DoesNotContain("HF1_PRIVATE_REVISION", JsonSerializer.Serialize(AccessPolicy.Project(archived, player.Id)));
        var tampered = Import(v2 with { Description = "Adulterada" }) with { ExpectedRevision = archived.Revision };
        Assert.Equal("catalog_revision_conflict", (await reconnected.Execute(f.Id, f.Gm, tampered)).Error);
        Assert.Equal(JsonSerializer.Serialize(archived), JsonSerializer.Serialize(await Reload()));
        await f.AssertNoReceipt(tampered.CommandId);
    }
}
