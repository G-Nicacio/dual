using System.Reflection;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Npgsql;

namespace Dualidade.Infrastructure;

public sealed class PostgresStore(NpgsqlDataSource source) : ICommandStore
{
    public static readonly CampaignId DemoCampaign = new(Guid.Parse("00000000-0000-4000-8000-000000000001"));
    public static readonly EntityId DemoActor = new(Guid.Parse("00000000-0000-4000-8000-000000000002"));
    internal static string Json<T>(T value) => JsonSerializer.Serialize(value);
    internal static T Parse<T>(object value) => JsonSerializer.Deserialize<T>((string)value)!;

    private static readonly (int Version, string Resource)[] Migrations =
    [
        (1, "001_foundation.sql"),
        (2, "002_identity.sql"),
        (3, "003_sheets.sql"),
        (4, "004_resources.sql"),
        (5, "005_assets.sql"),
        (6, "006_combat.sql"),
        (7, "007_arena.sql"),
        (8, "008_table.sql"),
        (9, "009_generation_drafts.sql"),
        (10, "010_generation_confirmation.sql"),
        (11, "011_retention.sql"),
    ];

    // Pronto somente com exatamente as migrações deste binário: banco atrasado ou mais novo não serve.
    public async Task<bool> SchemaCurrent(CancellationToken ct = default)
    {
        await using var command = source.CreateCommand("SELECT coalesce(array_agg(version ORDER BY version), '{}') FROM schema_migrations");
        return ((int[])(await command.ExecuteScalarAsync(ct))!).SequenceEqual(Migrations.Select(m => m.Version));
    }

    public async Task Migrate(CancellationToken ct = default, int through = int.MaxValue)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await PostgresEncoding.Ensure(connection, ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        await using (var setup = new NpgsqlCommand("SELECT pg_advisory_xact_lock(420000); CREATE TABLE IF NOT EXISTS schema_migrations (version integer PRIMARY KEY, checksum text NOT NULL)", connection, tx))
            await setup.ExecuteNonQueryAsync(ct);
        foreach (var (version, resource) in Migrations.Where(m => m.Version <= through))
        {
            using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream($"Dualidade.Infrastructure.Migrations.{resource}")!);
            var sql = await reader.ReadToEndAsync(ct);
            var checksum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sql)));
            await using var check = new NpgsqlCommand("SELECT checksum FROM schema_migrations WHERE version=$1", connection, tx);
            check.Parameters.AddWithValue(version);
            var existing = await check.ExecuteScalarAsync(ct);
            if (existing is string stored && stored != checksum) throw new InvalidOperationException("Migration checksum mismatch.");
            if (existing is null)
            {
                await using var migration = new NpgsqlCommand(sql, connection, tx);
                await migration.ExecuteNonQueryAsync(ct);
                await using var record = new NpgsqlCommand("INSERT INTO schema_migrations VALUES ($1, $2)", connection, tx);
                record.Parameters.AddWithValue(version); record.Parameters.AddWithValue(checksum);
                await record.ExecuteNonQueryAsync(ct);
            }
        }
        await tx.CommitAsync(ct);
    }

    public async Task SeedDevelopment(CancellationToken ct = default)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var initial = Json(new DiagnosticState(0, new(0), null));
        await using var command = new NpgsqlCommand("INSERT INTO diagnostic_state VALUES (@campaign, 0, @state::jsonb) ON CONFLICT DO NOTHING; INSERT INTO diagnostic_projection SELECT campaign_id, state FROM diagnostic_state WHERE campaign_id=@campaign ON CONFLICT DO NOTHING", connection, tx);
        command.Parameters.AddWithValue("campaign", DemoCampaign.Value);
        command.Parameters.AddWithValue("state", initial);
        await command.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<ICommandTransaction> Begin(CampaignId campaign, CancellationToken ct)
    {
        var connection = await source.OpenConnectionAsync(ct);
        var tx = await connection.BeginTransactionAsync(ct);
        try
        {
            await using var command = new NpgsqlCommand("SELECT state::text FROM diagnostic_state WHERE campaign_id=$1 FOR UPDATE", connection, tx);
            command.Parameters.AddWithValue(campaign.Value);
            var state = await command.ExecuteScalarAsync(ct) ?? throw new KeyNotFoundException();
            return new Transaction(connection, tx, campaign, Parse<DiagnosticState>(state));
        }
        catch { await tx.DisposeAsync(); await connection.DisposeAsync(); throw; }
    }

    public async Task<DiagnosticState> ReadProjection(CampaignId campaign, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT state::text FROM diagnostic_projection WHERE campaign_id=$1");
        command.Parameters.AddWithValue(campaign.Value);
        return Parse<DiagnosticState>(await command.ExecuteScalarAsync(ct) ?? throw new KeyNotFoundException());
    }

    // Sink local durável, idempotente. Transporte para espectadores pertence às próximas fases.
    public async Task<int> DeliverLocalOutbox(CancellationToken ct = default)
    {
        await using var command = source.CreateCommand("""
            UPDATE local_outbox o SET delivered_at=now()
            FROM domain_events e JOIN diagnostic_projection p ON p.campaign_id=e.campaign_id
            WHERE o.event_id=e.event_id AND o.delivered_at IS NULL
            AND (p.state->>'Revision')::bigint >= e.sequence
            """);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private sealed class Transaction(NpgsqlConnection connection, NpgsqlTransaction tx,
        CampaignId campaign, DiagnosticState state) : ICommandTransaction
    {
        public DiagnosticState State => state;
        public async Task<CommandReceipt?> FindReceipt(CommandId id, EntityId actor, CancellationToken ct)
        {
            await using var command = new NpgsqlCommand("SELECT json_build_object('Fingerprint',fingerprint,'Result',result)::text FROM command_receipts WHERE campaign_id=$1 AND actor_id=$2 AND command_id=$3", connection, tx);
            command.Parameters.AddWithValue(campaign.Value);
            command.Parameters.AddWithValue(actor.Value);
            command.Parameters.AddWithValue(id.Value);
            var result = await command.ExecuteScalarAsync(ct);
            return result is null ? null : Parse<CommandReceipt>(result);
        }

        public async Task Commit(Dualidade.Rules.DiagnosticInput input, EntityId actor, string fingerprint,
            DiagnosticState next, DiagnosticEvent evt, CancellationToken ct)
        {
            const string sql = """
                UPDATE diagnostic_state SET revision=@revision, state=@state::jsonb WHERE campaign_id=@campaign;
                UPDATE diagnostic_projection SET state=@state::jsonb WHERE campaign_id=@campaign;
                INSERT INTO domain_events VALUES (@eventId,@campaign,@revision,@event::jsonb);
                INSERT INTO command_receipts VALUES (@campaign,@actor,@command,@fingerprint,@result::jsonb);
                INSERT INTO local_outbox VALUES (@eventId,NULL);
                """;
            await using var command = new NpgsqlCommand(sql, connection, tx);
            command.Parameters.AddWithValue("campaign", campaign.Value);
            command.Parameters.AddWithValue("revision", next.Revision);
            command.Parameters.AddWithValue("state", Json(next));
            command.Parameters.AddWithValue("eventId", evt.Id.Value);
            command.Parameters.AddWithValue("event", Json(evt));
            command.Parameters.AddWithValue("actor", actor.Value);
            command.Parameters.AddWithValue("command", input.CommandId.Value);
            command.Parameters.AddWithValue("fingerprint", fingerprint);
            command.Parameters.AddWithValue("result", Json(Result<DiagnosticState>.Success(next)));
            await command.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async ValueTask DisposeAsync()
        {
            await tx.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
