using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed partial class L11QaCatalogTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string s) => s; public string Unprotect(string s) => s; }
    private sealed class Fixture(NpgsqlDataSource db, CampaignStore store, CampaignService service, Guid id, UserIdentity gm) : IAsyncDisposable
    {
        public readonly CampaignService Service = service;
        public readonly Guid Id = id;
        public readonly UserIdentity Gm = gm;
        public async Task<CampaignState> Read() { await using var tx = await store.Begin(Id, default); return tx.State; }
        public async Task<CampaignState?> Checkpoint(long revision) { await using var tx = await store.Begin(Id, default); return await tx.ReadCheckpoint(revision, default); }
        public async Task AssertNoReceipt(Guid command) { await using var tx = await store.Begin(Id, default); Assert.Null(await tx.FindReceipt(Gm.Id, command, default)); }
        public async Task<CampaignAck> Execute(CampaignCommand command)
        {
            var result = await Service.Execute(Id, Gm, command with { ExpectedRevision = (await Read()).Revision });
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        public ValueTask DisposeAsync() => db.DisposeAsync();
        public async Task<UserIdentity> Player()
        {
            var player = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
                .Provision($"l11qa-player-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
            var invite = await Execute(new(Guid.NewGuid(), 0, CampaignAction.CreateInvite, Email: player.Email));
            Assert.True((await Service.Execute(Id, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
            return player;
        }
    }
    private static async Task<Fixture> Create()
    {
        var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"l11qa-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        return new(db, store, new(store, new Codec(), TimeProvider.System), await store.Create(gm.Id, Guid.NewGuid(), "Fixture QA", default), gm);
    }
    private static TalentDefinition Talent(string version = "v1") => new("qa-talent", "Fixture", "fixture", 1, 1, [], "Fixture", "Fixture QA", version, true, true);
    private static CampaignCommand Import(TalentDefinition talent) => new(Guid.NewGuid(), 0, CampaignAction.ImportTalents, TalentCatalog: [talent], Reason: "Fixture QA");

    [PostgresFact]
    public async Task ExplicitCurrentRevisionAndOperationalAuthorizationPreserveAcquisitionAndHistory()
    {
        await using var f = await Create(); var player = await f.Player();
        var v1 = Talent() with { MaxUses = 2, RestRecharge = RechargeKind.Short, Effects = [new(TalentEffectKind.StrahlProjection, "Fixture", 2)] };
        await f.Execute(Import(v1));
        var character = (await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture"))).CreatedId!.Value;
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.Initialize)));
        CampaignCommand Acquire(Guid c) => new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: c, SheetChange: new(SheetAction.AcquireTalent, TalentId: v1.Id));
        var input = Acquire(character) with { ExpectedRevision = (await f.Read()).Revision };
        Assert.Equal("talent_executor_authorization_required", (await f.Service.PreviewSheet(f.Id, f.Gm, input)).Error);
        Assert.Equal("talent_executor_authorization_required", (await f.Service.Execute(f.Id, f.Gm, input)).Error);
        var approval = new CampaignCommand(Guid.NewGuid(), (await f.Read()).Revision, CampaignAction.AuthorizeTalentExecutor, TalentPin: new(v1.Id, v1.Version), Reason: "Fixture aprovada explicitamente");
        Assert.Equal("forbidden", (await f.Service.Execute(f.Id, player, approval)).Error);
        await f.Execute(approval); await f.Execute(Acquire(character));
        var acquired = JsonSerializer.Serialize((await f.Read()).Characters.Single().Sheet!.Talents);
        var v2 = v1 with { Version = "v2", Cost = 2, MaxUses = 3 };
        await f.Execute(Import(v2));
        var state = await f.Read();
        Assert.Equal(acquired, JsonSerializer.Serialize(state.Characters.Single().Sheet!.Talents));
        Assert.True(StrahlTalentRules.Has(state.Characters.Single().Sheet!, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlProjection));
        Assert.Single(state.TalentRevisionHistory!);
        Assert.False(TalentExecutorRules.Authorized(state, v2));
        Assert.All(CatalogEvidenceRules.Inspect(state, []).Value!, assessment => Assert.False(assessment.HasAutomationEvidence || assessment.HasGenerationEvidence));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.AuthorizeTalentExecutor, TalentPin: new(v2.Id, v2.Version), Reason: "Fixture v2"));
        var duplicate = Acquire(character) with { ExpectedRevision = (await f.Read()).Revision };
        Assert.Equal("talent_unavailable", (await f.Service.Execute(f.Id, f.Gm, duplicate)).Error);
        var second = (await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Fixture 2"))).CreatedId!.Value;
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: second, SheetChange: new(SheetAction.Initialize)));
        await f.Execute(Acquire(second));
        Assert.Equal("v2", Assert.Single((await f.Read()).Characters.Single(c => c.Id == second).Sheet!.Talents).Version);
        await f.Execute(Import(v2)); Assert.Single((await f.Read()).TalentRevisionHistory!);
        var reserved = v2 with { Version = "private-v3", Public = false, Source = "QA_PRIVATE_REVISION" };
        await f.Execute(Import(reserved));
        var projected = JsonSerializer.Serialize(AccessPolicy.Project(await f.Read(), player.Id));
        Assert.DoesNotContain("QA_PRIVATE_REVISION", projected); Assert.DoesNotContain("talentRevisionHistory", projected, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(acquired, JsonSerializer.Serialize((await f.Read()).Characters.Single(c => c.Id == character).Sheet!.Talents));
    }

    [Fact]
    public void SnapshotCorrectionKeepsCurrentHistoryAuthorizationsAndRevokedPermissions()
    {
        var gm = Guid.NewGuid(); var player = Guid.NewGuid(); var id = Guid.NewGuid();
        var saved = new CampaignState(Guid.NewGuid(), "Fixture", 1, [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player)],
            [new(id, "Fixture", "", "", "", false, null, Sheet: SheetRules.Create())], [new(id, player, true)], [], [], [], [], [], [], TalentCatalog: [Talent()]);
        var current = saved with { Revision = 2, Access = [], TalentCatalog = [Talent("v2")], TalentRevisionHistory = [Talent()], TalentExecutorAuthorizations = [new(new("qa-talent", "v2"), TalentExecutorRules.Fingerprint(Talent("v2")), gm, "Fixture conservada")], TalentRevisionHistoryIncomplete = true };
        var restored = TableRules.Restore(current, saved, Guid.NewGuid(), [], "Fixture correction");
        Assert.Empty(restored.Access); Assert.Equal(current.TalentRevisionHistory, restored.TalentRevisionHistory);
        Assert.Equal(current.TalentExecutorAuthorizations, restored.TalentExecutorAuthorizations);
        Assert.Equal("v2", Assert.Single(restored.TalentCatalog!).Version);
        Assert.False(AccessPolicy.CanView(restored, player, restored.Characters.Single()));
        var before = JsonSerializer.Serialize(restored);
        Assert.Equal("catalog_revision_conflict", SheetCatalog.PrepareImport(restored, [Talent("v2") with { Description = "Adulterada" }]).Error);
        Assert.Equal(before, JsonSerializer.Serialize(restored));
        Assert.Equal(JsonSerializer.Serialize(current.TalentCatalog), JsonSerializer.Serialize(restored.TalentCatalog));
        Assert.Equal(current.TalentRevisionHistoryIncomplete, restored.TalentRevisionHistoryIncomplete);
        var legacyProjection = JsonSerializer.Serialize(AccessPolicy.Project(saved, player));
        var privateOnly = saved with { TalentCatalog = [Talent(), Talent() with { Id = "reserved", Public = false, Verified = false }], TalentExecutorAuthorizations = [] };
        Assert.Equal(legacyProjection, JsonSerializer.Serialize(AccessPolicy.Project(privateOnly, player)));
    }

    [PostgresFact]
    public async Task RevisionHistoryAndAuthorizationRollbackWithOutboxAndConcurrentSelection()
    {
        await using var f = await Create(); await f.Execute(Import(Talent()));
        var command = Import(Talent("v2")) with { ExpectedRevision = (await f.Read()).Revision };
        var before = JsonSerializer.Serialize(await f.Read());
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_l11qa_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => f.Service.Execute(f.Id, f.Gm, command)); Assert.Equal(before, JsonSerializer.Serialize(await f.Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_l11qa_reject"); await remove.ExecuteNonQueryAsync(); }
        var alternate = command with { CommandId = Guid.NewGuid() };
        var results = await Task.WhenAll(f.Service.Execute(f.Id, f.Gm, command), f.Service.Execute(f.Id, f.Gm, alternate));
        Assert.Single(results, r => r.IsSuccess); Assert.Single(results, r => r.Error == "stale_revision");
        Assert.Single((await f.Read()).TalentRevisionHistory!);
        Assert.True((await f.Service.Execute(f.Id, f.Gm, results[0].IsSuccess ? command : alternate)).IsSuccess);
    }

    [PostgresFact]
    public async Task PublishedRevisionCannotBeForgottenAndReintroducedWithDifferentContent()
    {
        await using var f = await Create();
        await f.Execute(Import(Talent()));
        await f.Execute(Import(Talent("v2")));
        var before = JsonSerializer.Serialize(await f.Read());
        var command = Import(Talent() with { Description = "Changed" }) with { ExpectedRevision = (await f.Read()).Revision };
        Assert.Equal("catalog_revision_conflict", (await f.Service.Execute(f.Id, f.Gm, command)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await f.Read()));
        var legacy = (await f.Read()) with { TalentRevisionHistory = null, TalentRevisionHistoryIncomplete = null };
        Assert.Equal("talent_revision_history_incomplete", SheetCatalog.PrepareImport(legacy, [Talent()]).Error);
        Assert.True(SheetCatalog.PrepareImport(legacy, [Talent("v2")]).IsSuccess);
        var draftLegacy = legacy with { Audit = [], TalentCatalog = [Talent() with { Verified = false, Public = false }] };
        Assert.Equal("talent_revision_history_incomplete", SheetCatalog.PrepareImport(draftLegacy, [Talent()]).Error);
    }

    [PostgresFact]
    public async Task DryRunRejectsTheSameMissingReasonAsConfirmation()
    {
        await using var f = await Create();
        foreach (var command in new[]
        {
            Import(Talent()) with { Reason = null },
            Import(Talent()) with { CommandId = Guid.Empty },
            Import(Talent()) with { Name = new string('a', 101) },
            new CampaignCommand(Guid.NewGuid(), 0, CampaignAction.Assets, AssetChange: new(AssetAction.ImportCatalog, Catalog: new(), Reason: new string('a', 1001))),
            new CampaignCommand(Guid.NewGuid(), 0, CampaignAction.Assets, AssetChange: new(AssetAction.ImportCatalog, Catalog: new()))
        })
        {
            var input = command with { ExpectedRevision = (await f.Read()).Revision };
            var actual = await f.Service.Execute(f.Id, f.Gm, input);
            var preview = await f.Service.PreviewCatalogImport(f.Id, f.Gm, input);
            Assert.False(actual.IsSuccess);
            Assert.Equal(actual.Error, preview.Error);
        }
    }
}
