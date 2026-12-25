using Npgsql;

namespace Dualidade.Infrastructure;

public static class PostgresEncoding
{
    public static void RequireUtf8(string? encoding)
    {
        if (encoding != "UTF8")
            throw new InvalidOperationException("PostgreSQL database must use UTF8 server encoding. Preserve existing data and plan a migration before use.");
    }

    public static async Task Ensure(NpgsqlDataSource source, CancellationToken ct = default)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await Ensure(connection, ct);
    }

    internal static async Task Ensure(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SHOW server_encoding", connection);
        RequireUtf8(await command.ExecuteScalarAsync(ct) as string);
    }
}
