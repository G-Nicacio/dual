using Dualidade.Application;
using Dualidade.Domain;
using Npgsql;

namespace Dualidade.Infrastructure;

public sealed class CampaignStore(NpgsqlDataSource source) : ICampaignStore
{
    public async Task<Guid> Create(Guid actor, Guid commandId, string name, CancellationToken ct)
    {
        if (commandId == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new ArgumentException("invalid_command");
        await using var connection = await source.OpenConnectionAsync(ct); await using var tx = await connection.BeginTransactionAsync(ct);
        await using var readUser = new NpgsqlCommand("SELECT display_name FROM app_users WHERE id=$1", connection, tx);
        readUser.Parameters.AddWithValue(actor); var displayName = (string)(await readUser.ExecuteScalarAsync(ct) ?? throw new KeyNotFoundException());
        var evt = new AuditEntry(Guid.NewGuid(), 0, actor, "CampaignCreated", null, DateTimeOffset.UtcNow);
        var state = new CampaignState(Guid.NewGuid(), name.Trim(), 0, [new(actor, CampaignRole.GameMaster, displayName)], [], [], [], [], [], [], [evt], []);
        await using var command = new NpgsqlCommand("INSERT INTO app_campaigns VALUES ($1,$2,$3,$4,$5::jsonb) ON CONFLICT(creator_id,creation_command) DO NOTHING RETURNING id", connection, tx);
        command.Parameters.AddWithValue(state.Id); command.Parameters.AddWithValue(actor); command.Parameters.AddWithValue(commandId);
        command.Parameters.AddWithValue(name.Trim()); command.Parameters.AddWithValue(PostgresStore.Json(state));
        var inserted = await command.ExecuteScalarAsync(ct);
        if (inserted is not null)
        {
            await using var audit = new NpgsqlCommand("INSERT INTO campaign_events VALUES (@event,@campaign,0,@actor,@command,'identity-1',0,@audit::jsonb); INSERT INTO campaign_outbox VALUES (@event,@campaign,NULL)", connection, tx);
            audit.Parameters.AddWithValue("event", evt.Id); audit.Parameters.AddWithValue("campaign", state.Id);
            audit.Parameters.AddWithValue("actor", actor); audit.Parameters.AddWithValue("command", commandId); audit.Parameters.AddWithValue("audit", PostgresStore.Json(evt));
            await audit.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return state.Id;
        }
        await using var find = new NpgsqlCommand("SELECT id,creation_name FROM app_campaigns WHERE creator_id=$1 AND creation_command=$2", connection, tx);
        find.Parameters.AddWithValue(actor); find.Parameters.AddWithValue(commandId);
        await using var row = await find.ExecuteReaderAsync(ct); await row.ReadAsync(ct);
        if (row.GetString(1) != name.Trim()) throw new IdempotencyConflictException();
        return row.GetGuid(0);
    }
    public async Task<IReadOnlyList<(Guid Id, string Name)>> List(Guid actor, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT id,state->>'Name' FROM app_campaigns WHERE EXISTS (SELECT 1 FROM jsonb_array_elements(state->'Members') m WHERE m->>'UserId'=$1) ORDER BY state->>'Name',id");
        command.Parameters.AddWithValue(actor.ToString()); var results = new List<(Guid, string)>();
        await using var rows = await command.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct)) results.Add((rows.GetGuid(0), rows.GetString(1)));
        return results;
    }
    public async Task<ICampaignTransaction> Begin(Guid campaign, CancellationToken ct)
    {
        var connection = await source.OpenConnectionAsync(ct); var tx = await connection.BeginTransactionAsync(ct);
        try
        {
            await using var command = new NpgsqlCommand("SELECT state::text FROM app_campaigns WHERE id=$1 FOR UPDATE", connection, tx);
            command.Parameters.AddWithValue(campaign);
            var value = await command.ExecuteScalarAsync(ct) ?? throw new KeyNotFoundException();
            return new Transaction(connection, tx, PostgresStore.Parse<CampaignState>(value));
        }
        catch { await tx.DisposeAsync(); await connection.DisposeAsync(); throw; }
    }
    public async Task<T> WithProjection<T>(Guid campaign, Guid actor, Func<CampaignView?, Task<T>> consume, CancellationToken ct)
    {
        try
        {
            await using var tx = await Begin(campaign, ct);
            return await consume(AccessPolicy.Project(tx.State, actor));
        }
        catch (KeyNotFoundException) { return await consume(null); }
    }
    public async Task<IReadOnlyList<Guid>> Pending(CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT DISTINCT campaign_id FROM campaign_outbox WHERE delivered_at IS NULL");
        var campaigns = new List<Guid>(); await using var rows = await command.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct)) campaigns.Add(rows.GetGuid(0)); return campaigns;
    }
    public async Task Acknowledge(Guid campaign, long revision, CancellationToken ct)
    {
        await using var command = source.CreateCommand("UPDATE campaign_outbox o SET delivered_at=now() FROM campaign_events e WHERE o.event_id=e.event_id AND o.campaign_id=$1 AND e.sequence<=$2 AND o.delivered_at IS NULL");
        command.Parameters.AddWithValue(campaign); command.Parameters.AddWithValue(revision); await command.ExecuteNonQueryAsync(ct);
    }
    private sealed class Transaction(NpgsqlConnection connection, NpgsqlTransaction tx, CampaignState state) : ICampaignTransaction
    {
        public CampaignState State => state;
        public async Task SaveCheckpoint(CampaignState saved, TableCheckpoint metadata, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("INSERT INTO campaign_checkpoints VALUES ($1,$2,$3::jsonb,$4::jsonb) ON CONFLICT DO NOTHING", connection, tx);
            query.Parameters.AddWithValue(state.Id); query.Parameters.AddWithValue(saved.Revision); query.Parameters.AddWithValue(PostgresStore.Json(metadata)); query.Parameters.AddWithValue(PostgresStore.Json(saved));
            await query.ExecuteNonQueryAsync(ct);
        }
        public async Task<CampaignState?> ReadCheckpoint(long revision, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT state::text FROM campaign_checkpoints WHERE campaign_id=$1 AND revision=$2", connection, tx);
            query.Parameters.AddWithValue(state.Id); query.Parameters.AddWithValue(revision); var value = await query.ExecuteScalarAsync(ct); return value is null ? null : PostgresStore.Parse<CampaignState>(value);
        }
        public async Task<TableCheckpoint[]> Checkpoints(CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT metadata::text FROM campaign_checkpoints WHERE campaign_id=$1 ORDER BY revision DESC LIMIT 50", connection, tx);
            query.Parameters.AddWithValue(state.Id); var rows = new List<TableCheckpoint>(); await using var reader = await query.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) rows.Add(PostgresStore.Parse<TableCheckpoint>(reader.GetString(0))); return rows.ToArray();
        }
        public async Task<Guid[]> CommandsAfter(long revision, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT command_id FROM campaign_events WHERE campaign_id=$1 AND sequence>$2 AND sequence<=$3 AND event->>'Action' IN ('Combat','Arena','Resources','Assets','ChangeSheet') ORDER BY sequence", connection, tx);
            query.Parameters.AddWithValue(state.Id); query.Parameters.AddWithValue(revision); query.Parameters.AddWithValue(state.Revision);
            var ids = new List<Guid>(); await using var reader = await query.ExecuteReaderAsync(ct); while (await reader.ReadAsync(ct)) ids.Add(reader.GetGuid(0)); return ids.ToArray();
        }
        public async Task<CampaignReceipt?> FindReceipt(Guid actor, Guid commandId, CancellationToken ct)
        {
            await using var command = new NpgsqlCommand("SELECT receipt::text FROM campaign_receipts WHERE campaign_id=$1 AND actor_id=$2 AND command_id=$3", connection, tx);
            command.Parameters.AddWithValue(state.Id); command.Parameters.AddWithValue(actor); command.Parameters.AddWithValue(commandId);
            var value = await command.ExecuteScalarAsync(ct); return value is null ? null : PostgresStore.Parse<CampaignReceipt>(value);
        }
        public async Task Commit(CampaignState next, Guid actor, CampaignCommand input, CampaignReceipt receipt, CancellationToken ct)
        {
            var evt = next.Audit[^1];
            await using var command = new NpgsqlCommand("""
                UPDATE app_campaigns SET state=@state::jsonb WHERE id=@campaign;
                INSERT INTO campaign_receipts VALUES (@campaign,@actor,@command,@receipt::jsonb);
                INSERT INTO campaign_events VALUES (@event,@campaign,@sequence,@actor,@command,@rules,@gameTime,@audit::jsonb);
                INSERT INTO campaign_outbox VALUES (@event,@campaign,NULL);
                """, connection, tx);
            command.Parameters.AddWithValue("state", PostgresStore.Json(next)); command.Parameters.AddWithValue("campaign", next.Id);
            command.Parameters.AddWithValue("actor", actor); command.Parameters.AddWithValue("command", input.CommandId);
            command.Parameters.AddWithValue("receipt", PostgresStore.Json(receipt)); command.Parameters.AddWithValue("event", evt.Id);
            command.Parameters.AddWithValue("sequence", evt.Sequence); command.Parameters.AddWithValue("audit", PostgresStore.Json(evt));
            command.Parameters.AddWithValue("rules", input.Action == CampaignAction.Table ? Dualidade.Rules.TableRules.Version : input.Action == CampaignAction.Arena ? Dualidade.Rules.ArenaRules.Version : input.Action == CampaignAction.Combat ? Dualidade.Rules.CombatEngine.Version : input.Action == CampaignAction.Assets ? Dualidade.Rules.AssetEngine.Version : input.Action == CampaignAction.Resources ? Dualidade.Rules.ResourceEngine.Version : input.Action is CampaignAction.ChangeSheet or CampaignAction.ImportTalents or CampaignAction.SetMasteryCosts or CampaignAction.ImportMasteries or CampaignAction.AuthorizeTalentExecutor or CampaignAction.RevokeTalentExecutor ? Dualidade.Rules.SheetRules.Version : "identity-1");
            command.Parameters.AddWithValue("gameTime", next.Timeline?.Seconds ?? 0);
            await command.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct);
        }
        public async ValueTask DisposeAsync() { await tx.DisposeAsync(); await connection.DisposeAsync(); }
    }
}
