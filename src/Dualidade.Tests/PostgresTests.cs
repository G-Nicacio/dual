using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")))
            Skip = "Configure DUALIDADE_TEST_DB com banco PostgreSQL descartável e vazio.";
    }
}

[Collection("PostgreSQL")]
public sealed class PostgresTests
{
    [PostgresFact]
    public async Task MigrateFromEmptyCommitRollbackReplayAndOutbox()
    {
        await using var source = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var store = new PostgresStore(source);
        await store.Migrate(); await store.Migrate(); await store.SeedDevelopment(); await store.SeedDevelopment();
        var initial = await store.ReadProjection(PostgresStore.DemoCampaign, default);
        var rng = new CountingRandom(); var processor = new CommandProcessor(store, rng);
        var input = new DiagnosticInput(new(Guid.NewGuid()), PostgresStore.DemoCampaign, initial.Revision, DiagnosticEngine.Version, 2_000_001);
        var actor = new ActorContext(PostgresStore.DemoActor, PostgresStore.DemoCampaign);
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => processor.Execute(input, actor)));
        Assert.All(results, result => Assert.Equal(initial.Revision + 1, result.Value!.Revision));
        Assert.Equal(1, rng.Calls);
        Assert.Equal(results[0].Value, await store.ReadProjection(input.CampaignId, default));
        Assert.Equal("stale_revision", (await processor.Execute(input with { CommandId = new(Guid.NewGuid()) }, actor)).Error);
        Assert.Equal(1, rng.Calls);
        Assert.Equal(1, await store.DeliverLocalOutbox()); Assert.Equal(0, await store.DeliverLocalOutbox());
        await using var read = source.CreateCommand("SELECT event::text FROM domain_events WHERE event_id=(SELECT event_id FROM domain_events ORDER BY sequence DESC LIMIT 1)");
        var evt = System.Text.Json.JsonSerializer.Deserialize<DiagnosticEvent>((string)(await read.ExecuteScalarAsync())!)!;
        Assert.Equal(input.CommandId, evt.CausalId); Assert.Equal(input.RuleVersion, evt.RuleVersion);
        Assert.Equal(results[0].Value!.LastRoll, evt.Roll);
        await using var mutation = source.CreateCommand("DELETE FROM domain_events");
        await Assert.ThrowsAsync<PostgresException>(() => mutation.ExecuteNonQueryAsync());
        // Falha real após UPDATEs e INSERTs: outbox rejeita evento; toda a transação deve voltar.
        await using var sabotage = source.CreateCommand("ALTER TABLE local_outbox ADD CONSTRAINT fixture_reject CHECK (false) NOT VALID");
        await sabotage.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => processor.Execute(input with { CommandId = new(Guid.NewGuid()), ExpectedRevision = initial.Revision + 1 }, actor));
            Assert.Equal(results[0].Value, await store.ReadProjection(input.CampaignId, default));
            await using var count = source.CreateCommand("SELECT count(*) FROM domain_events");
            Assert.Equal(initial.Revision + 1, (long)(await count.ExecuteScalarAsync())!);
        }
        finally
        {
            await using var cleanup = source.CreateCommand("ALTER TABLE local_outbox DROP CONSTRAINT fixture_reject");
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
