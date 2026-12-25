using System.Security.Claims;
using Dualidade.Api;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Dualidade.Tests;

// Falhas de operação confirmadas na auditoria da BASE402, cada uma reproduzida antes da correção.
[Collection("PostgreSQL")]
public sealed partial class StabilityTests
{
    private const string Password = "fixture_password_only_42!";
    private sealed class Codec : IInviteCodec { public string Protect(string s) => s; public string Unprotect(string s) => s; }
    private sealed class Mesa(NpgsqlDataSource db, CampaignStore store, AccountStore accounts, Guid id, UserIdentity gm) : IAsyncDisposable
    {
        public readonly NpgsqlDataSource Db = db;
        public readonly CampaignStore Store = store;
        public readonly AccountStore Accounts = accounts;
        public readonly CampaignService Service = new(store, new Codec(), TimeProvider.System);
        public readonly Guid Id = id;
        public readonly UserIdentity Gm = gm;
        public static async Task<Mesa> Create()
        {
            var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
            await new PostgresStore(db).Migrate();
            var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
            var gm = await accounts.Provision($"st-{Guid.NewGuid():N}@dualidade.test", "Mestre", Password);
            var store = new CampaignStore(db);
            return new(db, store, accounts, await store.Create(gm.Id, Guid.NewGuid(), "Estabilidade", default), gm);
        }
        public async Task<CampaignState> Read() { await using var tx = await Store.Begin(Id, default); return tx.State; }
        public async Task<CampaignAck> Master(CampaignCommand command) => await As(Gm, command with { ExpectedRevision = (await Read()).Revision });
        public async Task<CampaignAck> As(UserIdentity actor, CampaignCommand command)
        {
            var result = await Service.Execute(Id, actor, command);
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        public async Task<UserIdentity> Player()
        {
            var player = await Accounts.Provision($"st-p-{Guid.NewGuid():N}@dualidade.test", "Jogador", Password);
            var invite = await Master(Command(CampaignAction.CreateInvite) with { Email = player.Email });
            await As(player, Command(CampaignAction.AcceptInvite) with { InviteCode = invite.ProtectedInviteCode });
            return player;
        }
        public async Task<Guid> Character(string name = "Ficha")
        {
            var character = (await Master(Command(CampaignAction.CreateCharacter) with { Name = name })).CreatedId!.Value;
            await Master(Command(CampaignAction.ChangeSheet, character) with { SheetChange = new(SheetAction.Initialize) });
            await Master(Command(CampaignAction.ChangeSheet, character) with { SheetChange = new(SheetAction.Configure, Secrets: new(EnergyStock: 1000), Reason: "Fixture") });
            await Master(Command(CampaignAction.ChangeSheet, character) with { SheetChange = new(SheetAction.SetResourceSnapshot, CurrentHp: 50, CurrentEnergy: 10, Reason: "Fixture") });
            await Master(Command(CampaignAction.Resources, character) with { ResourceChange = new(ResourceAction.Initialize, Configuration: new(ControlOverride: 1), Reason: "Fixture") });
            return character;
        }
        public async Task<Result<TablePreview>> Preview(TableChange change) =>
            await Service.PreviewTable(Id, Gm, Command(CampaignAction.Table) with { ExpectedRevision = (await Read()).Revision, TableChange = change });
        public async Task Table(TableChange change)
        {
            var command = Command(CampaignAction.Table) with { ExpectedRevision = (await Read()).Revision, TableChange = change };
            var preview = await Service.PreviewTable(Id, Gm, command); Assert.True(preview.IsSuccess, preview.Error);
            await As(Gm, command with { TableChange = change with { Approval = preview.Value!.Approval } });
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
    private static CampaignCommand Command(CampaignAction action, Guid? target = null) => new(Guid.NewGuid(), 0, action, TargetId: target);
    private static CampaignCommand Damage(Guid target, decimal amount) => Command(CampaignAction.Resources, target)
        with
    { ResourceChange = new(ResourceAction.Health, Health: new(HealthAction.Damage, amount, Origin: "fixture"), Reason: "Fixture") };

    [PostgresFact]
    public async Task PlayerNotesAndJournalDoNotBlockUndoAndSurviveIt()
    {
        await using var f = await Mesa.Create(); var player = await f.Player(); var character = await f.Character();
        await f.Master(Command(CampaignAction.AssignCharacter, character) with { UserId = player.Id });
        await f.Master(Damage(character, 1)); // checkpoint anterior ao dano desfeito
        var before = (await f.Read()).Revision; var hp = (await f.Read()).Characters.Single().Sheet!.CurrentHp;
        await f.Master(Damage(character, 20));
        var sheetRevision = (await f.Read()).Characters.Single().Revision;
        await f.As(player, Command(CampaignAction.EditCharacter, character) with { ExpectedRevision = sheetRevision, PlayerNotes = "anotei no meio do combate" });
        await f.Master(Command(CampaignAction.CreateEntry) with { Name = "Diário", Body = "Sessão 1" });
        await f.Master(Command(CampaignAction.RenameCampaign) with { Name = "Novo nome" });
        await f.Table(new(TableAction.Pause, "Fixture"));
        Assert.Contains((await f.Service.TableCheckpoints(f.Id, f.Gm)).Value!, c => c.Revision == before);
        var preview = await f.Preview(new(TableAction.Correct, "Fixture", CheckpointRevision: before));
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Contains(preview.Value!.DependentActions, a => a.Contains("EditCharacter") && a.EndsWith("mantida", StringComparison.Ordinal));
        await f.Table(new(TableAction.Correct, "Fixture", CheckpointRevision: before));
        var after = await f.Read();
        Assert.Equal(hp, after.Characters.Single().Sheet!.CurrentHp);
        Assert.Equal("anotei no meio do combate", after.Characters.Single().PlayerNotes);
        Assert.Equal("Sessão 1", Assert.Single(after.Entries).Body); Assert.Equal("Novo nome", after.Name);
    }

    [PostgresFact]
    public async Task KnowledgeAndAccessChangesRemainUndoBarriers()
    {
        await using var f = await Mesa.Create(); var player = await f.Player(); var character = await f.Character();
        await f.Master(Damage(character, 1)); var before = (await f.Read()).Revision;
        await f.Master(Damage(character, 5));
        await f.Master(Command(CampaignAction.AssignCharacter, character) with { UserId = player.Id });
        await f.Table(new(TableAction.Pause, "Fixture"));
        Assert.Equal("correction_barrier", (await f.Preview(new(TableAction.Correct, "Fixture", CheckpointRevision: before))).Error);
    }

    [Fact]
    public void FailureCauseHasTypeAndStackButNeverFreeText()
    {
        static Exception Thrown(Exception e) { try { throw e; } catch (Exception caught) { return caught; } }
        var secret = SafeFailure.Describe(Thrown(new InvalidOperationException("segredo do mestre: o rei morreu", new FormatException("outro segredo"))));
        Assert.Contains("System.InvalidOperationException <- System.FormatException", secret);
        Assert.Contains(nameof(FailureCauseHasTypeAndStackButNeverFreeText), secret);
        Assert.DoesNotContain("segredo", secret);
        Assert.Contains("[invalid_combat_target]", SafeFailure.Describe(new InvalidOperationException("invalid_combat_target")));
    }

    [PostgresFact]
    public async Task ReadinessRequiresExactlyTheMigrationsOfThisBuild()
    {
        await using var f = await Mesa.Create(); var store = new PostgresStore(f.Db);
        Assert.True(await store.SchemaCurrent());
        await using (var add = f.Db.CreateCommand("INSERT INTO schema_migrations VALUES (9999,'fixture')")) await add.ExecuteNonQueryAsync();
        try { Assert.False(await store.SchemaCurrent()); }
        finally { await using var remove = f.Db.CreateCommand("DELETE FROM schema_migrations WHERE version=9999"); await remove.ExecuteNonQueryAsync(); }
    }

    [PostgresFact]
    public async Task BackupRestoresIntoAnEmptyDatabaseAndRefusesAnExistingOne()
    {
        await using var f = await Mesa.Create(); var character = await f.Character("Ficha com \t aba, \\ barra e\nlinha");
        await f.Master(Damage(character, 7));
        var file = Path.Combine(Path.GetTempPath(), $"dualidade-{Guid.NewGuid():N}.zip");
        var name = $"dualidade_restore_{Guid.NewGuid():N}"; var target = new NpgsqlConnectionStringBuilder(f.Db.ConnectionString) { Password = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")).Password, Database = name, Pooling = false };
        try
        {
            await new PostgresBackup(f.Db).Save(file);
            Assert.Equal("backup_target_not_empty", (await Assert.ThrowsAsync<InvalidOperationException>(() => new PostgresBackup(f.Db).Restore(file))).Message);
            await using (var create = f.Db.CreateCommand($"CREATE DATABASE {name} TEMPLATE template0 ENCODING 'UTF8'")) await create.ExecuteNonQueryAsync();
            await using (var db = NpgsqlDataSource.Create(target))
            {
                await new PostgresBackup(db).Restore(file); Assert.True(await new PostgresStore(db).SchemaCurrent());
                var store = new CampaignStore(db);
                await using (var tx = await store.Begin(f.Id, default))
                    Assert.Equal(System.Text.Json.JsonSerializer.Serialize(await f.Read()), System.Text.Json.JsonSerializer.Serialize(tx.State));
                var service = new CampaignService(store, new Codec(), TimeProvider.System); // a mesa restaurada continua jogável
                var next = await service.Execute(f.Id, f.Gm, Damage(character, 1) with { ExpectedRevision = (await f.Read()).Revision });
                Assert.True(next.IsSuccess, next.Error);
            }
        }
        finally
        {
            File.Delete(file);
            await using var drop = f.Db.CreateCommand($"DROP DATABASE IF EXISTS {name}"); await drop.ExecuteNonQueryAsync();
        }
    }

    private sealed class Hub(Func<string, string, CancellationToken, Task> send) : IHubContext<CampaignHub>, IHubClients
    {
        private sealed class Proxy(string connection, Func<string, string, CancellationToken, Task> send) : IClientProxy
        { public Task SendCoreAsync(string method, object?[] args, CancellationToken ct = default) => send(connection, method, ct); }
        public IHubClients Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();
        public IClientProxy Client(string connectionId) => new Proxy(connectionId, send);
        public IClientProxy All => throw new NotSupportedException();
        public IClientProxy AllExcept(IReadOnlyList<string> excluded) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> ids) => throw new NotSupportedException();
        public IClientProxy Group(string name) => throw new NotSupportedException();
        public IClientProxy GroupExcept(string name, IReadOnlyList<string> excluded) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> names) => throw new NotSupportedException();
        public IClientProxy User(string id) => throw new NotSupportedException();
        public IClientProxy Users(IReadOnlyList<string> ids) => throw new NotSupportedException();
    }
    private static async Task<ClaimsPrincipal> Login(Mesa f, UserIdentity user)
    {
        var login = (await f.Accounts.Login(user.Email, Password, default))!.Value;
        return SessionIdentity.Principal(login.User, login.Session);
    }

    [PostgresFact]
    public async Task SlowConnectionNeitherLocksTheCampaignNorDelaysTheOthers()
    {
        await using var f = await Mesa.Create(); var player = await f.Player();
        var stuck = false; var stuckReached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var received = new System.Collections.Concurrent.ConcurrentQueue<(string Connection, string Method)>();
        var delivery = new ProjectionDelivery(f.Store, f.Accounts, new Hub(async (connection, method, ct) =>
        {
            if (stuck && connection == "lento") { stuckReached.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); }
            received.Enqueue((connection, method));
        }), LoggerFactory.Create(_ => { }).CreateLogger<ProjectionDelivery>());
        var aborted = false;
        await delivery.Subscribe("lento", await Login(f, player), f.Id, () => aborted = true, default);
        await delivery.Subscribe("rapido", await Login(f, f.Gm), f.Id, () => { }, default);
        received.Clear(); stuck = true;
        await f.Master(Command(CampaignAction.RenameCampaign) with { Name = "Mudou" });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await delivery.PublishAfterCommand(f.Id); await stuckReached.Task;
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(3)); // quem mandou o comando não espera o prazo inteiro
        Assert.Contains(("rapido", "Projection"), received);
        clock.Restart(); await f.Master(Command(CampaignAction.RenameCampaign) with { Name = "De novo" });
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1)); // a campanha segue aceitando comandos
        for (var i = 0; i < 80 && !aborted; i++) await Task.Delay(100);
        Assert.True(aborted); Assert.DoesNotContain(received, r => r.Connection == "lento");
    }

    [PostgresFact]
    public async Task RevokedMemberGetsRevocationAndNothingAfterIt()
    {
        await using var f = await Mesa.Create(); var player = await f.Player();
        var received = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var delivery = new ProjectionDelivery(f.Store, f.Accounts, new Hub((_, method, _) => { received.Enqueue(method); return Task.CompletedTask; }),
            LoggerFactory.Create(_ => { }).CreateLogger<ProjectionDelivery>());
        await delivery.Subscribe("jogador", await Login(f, player), f.Id, () => { }, default);
        await f.Master(Command(CampaignAction.RemoveMember) with { UserId = player.Id });
        await delivery.Publish(f.Id, default);
        await f.Master(Command(CampaignAction.RenameCampaign) with { Name = "Depois" });
        await delivery.Publish(f.Id, default);
        Assert.Equal(["Projection", "AccessRevoked"], received);
    }
}
