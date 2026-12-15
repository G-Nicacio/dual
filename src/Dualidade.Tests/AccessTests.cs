using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class AccessTests
{
    private static readonly Guid Gm = Guid.NewGuid(), A = Guid.NewGuid(), B = Guid.NewGuid();
    private static CampaignState Fixture() => new(Guid.NewGuid(), "Mesa de teste", 5,
        [new(Gm, CampaignRole.GameMaster), new(A, CampaignRole.Player), new(B, CampaignRole.Player)],
        [new(Guid.NewGuid(), "Ficha A", "público", "notas A", "MESTRE_APENAS", false, null),
         new(Guid.NewGuid(), "Ficha B", "público", "notas B", "MESTRE_APENAS", true, null),
         new(Guid.NewGuid(), "RESERVADO", "segredo", "segredo", "segredo", false, null)], [], [], [], [], [], [], []);

    [Fact]
    public void S001_ObjectFieldAndActionAreIndependent()
    {
        var state = Fixture(); state.Access.Add(new(state.Characters[0].Id, A, true));
        var view = AccessPolicy.Project(state, A)!;
        Assert.Equal(2, view.Characters.Count);
        Assert.True(view.Characters[0].CanControl); Assert.False(view.Characters[1].CanControl);
        Assert.Equal("notas A", view.Characters[0].PlayerNotes); Assert.Null(view.Characters[1].PlayerNotes);
        Assert.All(view.Characters, c => Assert.Null(c.GmNotes)); Assert.Empty(view.Members); Assert.Empty(view.Invites);
        Assert.Null(AccessPolicy.Project(state, Guid.NewGuid()));
    }

    [Fact]
    public void S002_SecretDoesNotChangeAnyPlayerProjectionIncludingCountsAndRevisions()
    {
        var state = Fixture(); state.Characters[0] = state.Characters[0] with { ShortcutId = state.Characters[2].Id };
        state.Access.Add(new(state.Characters[0].Id, A, true));
        var before = JsonSerializer.Serialize(AccessPolicy.Project(state, A));
        state.Characters.RemoveAt(2);
        state = state with { Revision = 999 };
        Assert.Equal(before, JsonSerializer.Serialize(AccessPolicy.Project(state, A)));
        Assert.DoesNotContain("RESERVADO", before); Assert.DoesNotContain("MESTRE_APENAS", before);
    }

    [Fact]
    public void KnowledgeIsFilteredForEverySurfaceAndIsNotOwnership()
    {
        var state = Fixture(); state.Access.Add(new(state.Characters[0].Id, A, true));
        foreach (var surface in Enum.GetValues<EntrySurface>())
        {
            var entry = new ProtectedEntry(Guid.NewGuid(), surface, "oculto", "privado", false);
            state.Entries.Add(entry);
            Assert.Empty(AccessPolicy.Project(state, A)!.Entries);
        }
        state.Knowledge.Add(new(state.Entries[0].Id, A));
        Assert.Single(AccessPolicy.Project(state, A)!.Entries); Assert.Empty(AccessPolicy.Project(state, B)!.Entries);
        Assert.Equal(6, AccessPolicy.Project(state, Gm)!.Entries.Count);
    }

    [Fact]
    public void S005_IndependentRecordsAndFilteredShortcutDoNotMutateSceneState()
    {
        var state = Fixture(); var alternative = state.Characters[1].Id;
        state.Characters[0] = state.Characters[0] with { ShortcutId = alternative };
        state.Access.Add(new(state.Characters[0].Id, A, true));
        var json = JsonSerializer.Serialize(state);
        Assert.Equal(alternative, AccessPolicy.Project(state, A)!.Characters[0].ShortcutId);
        _ = AccessPolicy.Project(state, Gm); _ = AccessPolicy.Project(state, B);
        Assert.Equal(json, JsonSerializer.Serialize(state));
        Assert.NotEqual(state.Characters[0].Id, state.Characters[1].Id);
    }

    [PostgresFact]
    public async Task IdentityInvitesAuthorizationIdempotencyRevocationAndTransactionalAudit()
    {
        await using var source = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(source).Migrate();
        var accounts = new AccountStore(source, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        const string password = "fictional_fixture_password_42!";
        var unique = Guid.NewGuid().ToString("N");
        var gm = await accounts.Provision($"gm-{unique}@dualidade.test", "Mestre", password);
        var a = await accounts.Provision($"a-{unique}@dualidade.test", "A", password);
        var b = await accounts.Provision($"b-{unique}@dualidade.test", "B", password);
        Assert.Null(await accounts.Login(a.Email, "wrong", default));
        var login = await accounts.Login(a.Email, password, default);
        Assert.NotNull(login); Assert.Equal(a.Id, (await accounts.Session(login.Value.Session))!.Id);
        await accounts.Logout(login.Value.Session, default); Assert.Null(await accounts.Session(login.Value.Session));
        var store = new CampaignStore(source); var codec = new TestCodec(); var service = new CampaignService(store, codec, TimeProvider.System);
        var creation = Guid.NewGuid(); var campaign = await store.Create(gm.Id, creation, "Teste", default);
        Assert.Equal(campaign, await store.Create(gm.Id, creation, "Teste", default));
        await Assert.ThrowsAsync<IdempotencyConflictException>(() => store.Create(gm.Id, creation, "Outro nome", default));
        async Task<CampaignAck> Execute(UserIdentity user, CampaignCommand command)
        {
            var result = await service.Execute(campaign, user, command); Assert.Null(result.Error); return result.Value!;
        }
        async Task<long> Revision() { await using var tx = await store.Begin(campaign, default); return tx.State.Revision; }
        async Task Add(UserIdentity player)
        {
            var invite = await Execute(gm, new(Guid.NewGuid(), await Revision(), CampaignAction.CreateInvite, Email: player.Email));
            var code = codec.Unprotect(invite.ProtectedInviteCode!);
            var accept = new CampaignCommand(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: code);
            var wrong = await service.Execute(campaign, player.Id == a.Id ? b : a, accept);
            Assert.Equal("not_found", wrong.Error);
            await Execute(player, accept);
            Assert.Equal("not_found", (await service.Execute(campaign, player, accept with { CommandId = Guid.NewGuid() })).Error);
        }
        await Add(a); await Add(b);
        var created = await Execute(gm, new(Guid.NewGuid(), await Revision(), CampaignAction.CreateCharacter, Name: "A", GmNotes: "CONFIDENTIAL"));
        var character = created.CreatedId!.Value;
        await Execute(gm, new(Guid.NewGuid(), await Revision(), CampaignAction.AssignCharacter, TargetId: character, UserId: a.Id));
        var edit = new CampaignCommand(Guid.NewGuid(), 0, CampaignAction.EditCharacter, TargetId: character, PlayerNotes: "Persistiu");
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => service.Execute(campaign, a, edit)));
        Assert.All(results, r => Assert.True(r.IsSuccess));
        Assert.Equal("forbidden", (await service.Execute(campaign, a, edit with { CommandId = Guid.NewGuid(), ExpectedRevision = 1, GmNotes = "forjado" })).Error);
        Assert.Equal("not_found", (await service.Execute(campaign, b, edit)).Error);
        Assert.Equal("idempotency_conflict", (await service.Execute(campaign, a, edit with { PlayerNotes = "alterada" })).Error);
        var another = await store.Create(b.Id, Guid.NewGuid(), "Outra campanha", default);
        Assert.Equal("not_found", (await service.Execute(another, a, edit)).Error);
        // Rejeição após atualização do snapshot força rollback de toda a unidade de trabalho.
        await using (var fail = source.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_campaign_reject CHECK (false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        var prior = await Revision();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, new(Guid.NewGuid(), prior, CampaignAction.CreateCharacter, Name: "rollback")));
            Assert.Equal(prior, await Revision());
        }
        finally { await using var drop = source.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_campaign_reject"); await drop.ExecuteNonQueryAsync(); }
        await Execute(gm, new(Guid.NewGuid(), await Revision(), CampaignAction.RevokeCharacter, TargetId: character, UserId: a.Id));
        Assert.Equal("not_found", (await service.Execute(campaign, a, edit)).Error); // recibo antigo não restaura permissão
        var projection = await store.WithProjection(campaign, a.Id, view => Task.FromResult(view), default);
        Assert.Empty(projection!.Characters); Assert.Empty(projection.Notifications);
        await Execute(gm, new(Guid.NewGuid(), await Revision(), CampaignAction.RemoveMember, UserId: a.Id));
        Assert.DoesNotContain(await store.List(a.Id, default), c => c.Id == campaign);
        Assert.Null(await store.WithProjection(campaign, a.Id, view => Task.FromResult(view), default));
        await using var audit = source.CreateCommand("SELECT count(*) FROM campaign_events WHERE campaign_id=$1");
        audit.Parameters.AddWithValue(campaign); Assert.Equal(await Revision() + 1, (long)(await audit.ExecuteScalarAsync())!);
        await using var mutation = source.CreateCommand("DELETE FROM campaign_events WHERE campaign_id=$1");
        mutation.Parameters.AddWithValue(campaign); await Assert.ThrowsAsync<PostgresException>(() => mutation.ExecuteNonQueryAsync());
    }
    private sealed class TestCodec : IInviteCodec
    {
        public string Protect(string code) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(code));
        public string Unprotect(string code) => System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(code));
    }
    [PostgresFact]
    public async Task ExpiryLockoutAndExpiredInviteAreEnforcedByTheServerClock()
    {
        await using var source = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(source).Migrate(); var clock = new TestClock();
        var accounts = new AccountStore(source, new PasswordHasher<UserIdentity>(), clock);
        var actor = await accounts.Provision($"expiry-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fictional_password_42!");
        for (var i = 0; i < 5; i++) Assert.Null(await accounts.Login(actor.Email, "wrong", default));
        Assert.Null(await accounts.Login(actor.Email, "fictional_password_42!", default));
        clock.Now = clock.Now.AddMinutes(2);
        var session = (await accounts.Login(actor.Email, "fictional_password_42!", default))!.Value;
        Assert.NotNull(await accounts.Session(session.Session)); clock.Now = clock.Now.AddHours(9);
        Assert.Null(await accounts.Session(session.Session));
        var store = new CampaignStore(source); var codec = new TestCodec(); var service = new CampaignService(store, codec, clock);
        var campaign = await store.Create(actor.Id, Guid.NewGuid(), "Expiração", default);
        var invite = await service.Execute(campaign, actor, new(Guid.NewGuid(), 0, CampaignAction.CreateInvite, Email: actor.Email));
        Assert.True(invite.IsSuccess); clock.Now = clock.Now.AddDays(3);
        var accept = await service.Execute(campaign, actor, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: codec.Unprotect(invite.Value!.ProtectedInviteCode!)));
        Assert.Equal("not_found", accept.Error);
    }
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
