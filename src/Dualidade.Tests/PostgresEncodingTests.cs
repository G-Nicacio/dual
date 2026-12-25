using Dualidade.Infrastructure;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class PostgresEncodingTests
{
    [Fact]
    public void EncodingGateRejectsLegacyAndUnknownEncoding()
    {
        PostgresEncoding.RequireUtf8("UTF8");
        foreach (var encoding in new[] { "WIN1252", "LATIN1", "SQL_ASCII", "", null })
            Assert.Throws<InvalidOperationException>(() => PostgresEncoding.RequireUtf8(encoding));
    }

    [PostgresFact]
    public async Task ConfiguredDatabaseSupportsUnicodeJsonbAndAllMigrations()
    {
        await using var source = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await PostgresEncoding.Ensure(source);
        await new PostgresStore(source).Migrate();
        await using var command = source.CreateCommand("SELECT $1::jsonb->>'value'");
        command.Parameters.AddWithValue("""{"value":"\u2192\ud83d\udc09\u00e7"}""");
        Assert.Equal("\u2192\U0001F409\u00e7", await command.ExecuteScalarAsync());
        await using var migrations = source.CreateCommand("SELECT count(*) FROM schema_migrations WHERE version IN (1,2,3,4,5,6,7,8,9,10)");
        Assert.Equal(10L, await migrations.ExecuteScalarAsync());
    }
}
