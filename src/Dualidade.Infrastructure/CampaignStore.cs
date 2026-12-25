using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Infrastructure;

public sealed record CombatEventPage(CombatEventView[] Events, bool More);

public sealed class CampaignStore(NpgsqlDataSource source) : ICampaignStore, IGenerationDraftStore, IGenerationConfirmationStore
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
            return new Transaction(connection, tx, CampaignRetention.RequireKnownSchema(PostgresStore.Parse<CampaignState>(value)));
        }
        catch { await tx.DisposeAsync(); await connection.DisposeAsync(); throw; }
    }
    public async Task<IGenerationDraftTransaction> BeginDraft(Guid campaign, CancellationToken ct) =>
        (IGenerationDraftTransaction)await Begin(campaign, ct);

    public async Task<IGenerationConfirmationTransaction> BeginConfirmation(Guid campaign, CancellationToken ct) =>
        (IGenerationConfirmationTransaction)await Begin(campaign, ct);

    // A trava cobre somente a leitura: nada que dependa da rede de alguém pode segurar a campanha.
    public async Task<CampaignView?> Project(Guid campaign, Guid actor, CancellationToken ct)
    {
        CampaignState state;
        try { await using var tx = await Begin(campaign, ct); state = tx.State; }
        catch (KeyNotFoundException) { return null; }
        return AccessPolicy.Project(state, actor);
    }
    // null: não participa. Forbidden: participa, mas não é mestre.
    public async Task<Result<AuditEntry[]>?> Audit(Guid campaign, Guid actor, CancellationToken ct)
    {
        CampaignState state;
        try { await using var tx = await Begin(campaign, ct); state = tx.State; }
        catch (KeyNotFoundException) { return null; }
        if (!AccessPolicy.IsMember(state, actor)) return null;
        if (!AccessPolicy.IsGameMaster(state, actor)) return Result<AuditEntry[]>.Fail("forbidden");
        await using var command = source.CreateCommand("SELECT event::text FROM campaign_events WHERE campaign_id=$1 AND sequence<=$2 ORDER BY sequence");
        command.Parameters.AddWithValue(campaign); command.Parameters.AddWithValue(state.Revision);
        var entries = new List<AuditEntry>(); await using var rows = await command.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct)) entries.Add(PostgresStore.Parse<AuditEntry>(rows.GetString(0)));
        return Result<AuditEntry[]>.Success(entries.ToArray());
    }
    // null: não participa ou a ficha não existe. Lê os eventos gravados, porque o estado da campanha só guarda os mais recentes.
    public Task<Result<InitialDeficitView>?> InitialDeficits(Guid campaign, Guid actor, Guid character, CancellationToken ct) =>
        CreationRecord(campaign, actor, character, GenerationInitialDeficits.Find, ct);
    public Task<Result<InitialInjuryView>?> InitialInjuries(Guid campaign, Guid actor, Guid character, CancellationToken ct) =>
        CreationRecord(campaign, actor, character, GenerationInitialInjuries.Find, ct);
    public Task<Result<InitialNaturalView>?> InitialNaturals(Guid campaign, Guid actor, Guid character, CancellationToken ct) =>
        CreationRecord(campaign, actor, character, GenerationInitialNaturals.Find, ct);
    private async Task<Result<T>?> CreationRecord<T>(Guid campaign, Guid actor, Guid character, Func<IEnumerable<AuditEntry>, Guid, Result<T>> find, CancellationToken ct)
    {
        CampaignState state;
        try { await using var tx = await Begin(campaign, ct); state = tx.State; }
        catch (KeyNotFoundException) { return null; }
        if (!AccessPolicy.IsMember(state, actor)) return null;
        if (!AccessPolicy.IsGameMaster(state, actor)) return Result<T>.Fail("forbidden");
        if (!state.Characters.Any(c => c.Id == character)) return null;
        await using var command = source.CreateCommand("""
            SELECT event::text FROM campaign_events WHERE campaign_id=$1 AND sequence<=$2
                AND event->>'Action'=$3 AND strpos(event->>'Detail',$4)>0 ORDER BY sequence
            """);
        command.Parameters.AddWithValue(campaign); command.Parameters.AddWithValue(state.Revision);
        command.Parameters.AddWithValue(GenerationCreationRecords.AuditAction); command.Parameters.AddWithValue(character.ToString("D"));
        var entries = new List<AuditEntry>(); await using var rows = await command.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct)) entries.Add(PostgresStore.Parse<AuditEntry>(rows.GetString(0)));
        return find(entries, character);
    }
    // Eventos antigos passam pela mesma projeção dos recentes, então o sigilo de hoje vale também para o arquivo.
    public async Task<CombatEventPage?> CombatHistory(Guid campaign, Guid actor, string encounter, int page, CancellationToken ct)
    {
        const int size = CampaignRetention.LiveCombatEvents;
        CampaignState state; Encounter live; CombatEvent[] events;
        try
        {
            // Autorização e arquivo saem da mesma trava: evento posterior a uma revogação nunca entra na página.
            await using var tx = await Begin(campaign, ct); state = tx.State;
            if (!AccessPolicy.IsMember(state, actor) || state.Encounters?.FirstOrDefault(e => e.Id == encounter) is not { } found) return null;
            live = found; events = await ((Transaction)tx).ArchivedCombat(encounter, size + 1, (long)page * size, ct);
        }
        catch (KeyNotFoundException) { return null; }
        var shown = events.Take(size).Reverse().ToArray();
        var view = CombatProjection.Project(state with { Encounters = [live with { Events = shown }] }, actor).FirstOrDefault();
        return view is null ? null : new(view.Events, events.Length > size);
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
    private sealed class Transaction(NpgsqlConnection connection, NpgsqlTransaction tx, CampaignState state) : ICampaignTransaction, IGenerationDraftTransaction, IGenerationConfirmationTransaction
    {
        public CampaignState State => state;
        public async Task<CombatEvent[]> ArchivedCombat(string encounter, int limit, long offset, CancellationToken ct)
        {
            await using var command = new NpgsqlCommand("SELECT event::text FROM campaign_combat_events WHERE campaign_id=$1 AND encounter_id=$2 ORDER BY sequence DESC LIMIT $3 OFFSET $4", connection, tx);
            command.Parameters.AddWithValue(state.Id); command.Parameters.AddWithValue(encounter); command.Parameters.AddWithValue(limit); command.Parameters.AddWithValue(offset);
            var events = new List<CombatEvent>(); await using var rows = await command.ExecuteReaderAsync(ct);
            while (await rows.ReadAsync(ct)) events.Add(PostgresStore.Parse<CombatEvent>(rows.GetString(0)));
            return [.. events];
        }
        public async Task<GenerationDraftDocument?> ReadLatest(Guid draft, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("""
                SELECT revision,campaign_revision,updated_by,schema_version,snapshot_json,snapshot_hash
                FROM generation_draft_revisions WHERE campaign_id=$1 AND draft_id=$2
                ORDER BY revision DESC LIMIT 1
                """, connection, tx);
            query.Parameters.AddWithValue(state.Id);
            query.Parameters.AddWithValue(draft);
            await using var reader = await query.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? new GenerationDraftDocument(state.Id, draft, reader.GetInt64(0),
                reader.GetInt64(1), reader.GetGuid(2), reader.GetInt32(3), reader.GetString(4), reader.GetString(5)) : null;
        }
        public async Task<GenerationDraftDocument?> ReadRevision(Guid draft, long revision, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("""
                SELECT revision,campaign_revision,updated_by,schema_version,snapshot_json,snapshot_hash
                FROM generation_draft_revisions WHERE campaign_id=$1 AND draft_id=$2 AND revision=$3
                """, connection, tx);
            query.Parameters.AddWithValue(state.Id);
            query.Parameters.AddWithValue(draft);
            query.Parameters.AddWithValue(revision);
            await using var reader = await query.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? new GenerationDraftDocument(state.Id, draft, reader.GetInt64(0),
                reader.GetInt64(1), reader.GetGuid(2), reader.GetInt32(3), reader.GetString(4), reader.GetString(5)) : null;
        }

        public async Task<GenerationDraftDocument[]> ReadLatestPage(Guid? after, int limit, int[] formats, bool inside, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("""
                SELECT DISTINCT ON (d.draft_id) d.draft_id,d.revision,d.campaign_revision,d.updated_by,d.schema_version,d.snapshot_json,d.snapshot_hash
                FROM generation_draft_revisions d WHERE d.campaign_id=$1 AND ($2::uuid IS NULL OR d.draft_id>$2::uuid)
                    AND EXISTS (SELECT 1 FROM generation_draft_revisions f WHERE f.campaign_id=d.campaign_id AND f.draft_id=d.draft_id AND (f.schema_version=ANY($4))=$5)
                ORDER BY d.draft_id,d.revision DESC LIMIT $3
                """, connection, tx);
            query.Parameters.AddWithValue(state.Id);
            query.Parameters.AddWithValue(NpgsqlTypes.NpgsqlDbType.Uuid, (object?)after ?? DBNull.Value);
            query.Parameters.AddWithValue(limit);
            query.Parameters.AddWithValue(formats);
            query.Parameters.AddWithValue(inside);
            var documents = new List<GenerationDraftDocument>();
            await using var reader = await query.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                documents.Add(new(state.Id, reader.GetGuid(0), reader.GetInt64(1), reader.GetInt64(2),
                    reader.GetGuid(3), reader.GetInt32(4), reader.GetString(5), reader.GetString(6)));
            return documents.ToArray();
        }

        public async Task Append(GenerationDraftDocument document, CancellationToken ct)
        {
            if (document.CampaignId != state.Id || document.CampaignRevision != state.Revision)
                throw new InvalidOperationException("Draft transaction scope mismatch.");
            await using var query = new NpgsqlCommand("""
                INSERT INTO generation_draft_revisions
                (campaign_id,draft_id,revision,campaign_revision,updated_by,schema_version,snapshot_json,snapshot_hash)
                VALUES ($1,$2,$3,$4,$5,$6,$7,$8)
                """, connection, tx);
            query.Parameters.AddWithValue(document.CampaignId);
            query.Parameters.AddWithValue(document.DraftId);
            query.Parameters.AddWithValue(document.Revision);
            query.Parameters.AddWithValue(document.CampaignRevision);
            query.Parameters.AddWithValue(document.UpdatedBy);
            query.Parameters.AddWithValue(document.SchemaVersion);
            query.Parameters.AddWithValue(document.SnapshotJson);
            query.Parameters.AddWithValue(document.SnapshotHash);
            await query.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async Task<GenerationConfirmationReceipt?> FindConfirmation(Guid actor, Guid commandId, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT receipt::text FROM generation_confirmation_receipts WHERE campaign_id=$1 AND actor_id=$2 AND command_id=$3", connection, tx);
            query.Parameters.AddWithValue(state.Id);
            query.Parameters.AddWithValue(actor);
            query.Parameters.AddWithValue(commandId);
            var value = await query.ExecuteScalarAsync(ct);
            return value is null ? null : PostgresStore.Parse<GenerationConfirmationReceipt>(value);
        }
        public async Task<bool> CommandAlreadyUsed(Guid actor, Guid commandId, CancellationToken ct) =>
            await FindReceipt(actor, commandId, ct) is not null;

        public async Task<string[]> ConfirmedCandidates(Guid draft, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT candidate_id FROM generation_confirmed_candidates WHERE campaign_id=$1 AND draft_id=$2", connection, tx);
            query.Parameters.AddWithValue(state.Id);
            query.Parameters.AddWithValue(draft);
            var ids = new List<string>();
            await using var rows = await query.ExecuteReaderAsync(ct);
            while (await rows.ReadAsync(ct)) ids.Add(rows.GetString(0));
            return ids.ToArray();
        }
        // Os rascunhos confirmados são permanentes; a auditoria dentro do estado é podada e não serviria de prova.
        public async Task<Guid[]> UsedNaturalGrants(Guid[] grants, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("""
                SELECT DISTINCT (entry->>'Id')::uuid
                FROM generation_confirmed_candidates AS used
                JOIN generation_draft_revisions AS saved
                    ON saved.campaign_id=used.campaign_id AND saved.draft_id=used.draft_id AND saved.revision=used.draft_revision
                CROSS JOIN LATERAL jsonb_array_elements(saved.snapshot_json::jsonb->'Preview'->'InitialNaturals') AS entry
                WHERE used.campaign_id=$1 AND used.candidate_id='quick-' || (entry->>'Slot') AND (entry->>'Id')::uuid=ANY($2)
                """, connection, tx);
            query.Parameters.AddWithValue(state.Id);
            query.Parameters.AddWithValue(grants);
            var ids = new List<Guid>();
            await using var rows = await query.ExecuteReaderAsync(ct);
            while (await rows.ReadAsync(ct)) ids.Add(rows.GetGuid(0));
            return ids.ToArray();
        }
        public async Task CommitConfirmation(CampaignState next, Guid actor, GenerationConfirmationReceipt receipt, CancellationToken ct)
        {
            var ack = receipt.Ack;
            if (next.Id != state.Id || next.Revision != checked(state.Revision + 1) || ack.CampaignRevision != next.Revision)
                throw new InvalidOperationException("Confirmation transaction scope mismatch.");
            await using (var query = new NpgsqlCommand("INSERT INTO generation_confirmation_receipts VALUES ($1,$2,$3,$4::jsonb)", connection, tx))
            {
                query.Parameters.AddWithValue(state.Id);
                query.Parameters.AddWithValue(actor);
                query.Parameters.AddWithValue(ack.CommandId);
                query.Parameters.AddWithValue(PostgresStore.Json(receipt));
                await query.ExecuteNonQueryAsync(ct);
            }
            foreach (var character in ack.Characters)
            {
                await using var query = new NpgsqlCommand("INSERT INTO generation_confirmed_candidates VALUES ($1,$2,$3,$4,$5)", connection, tx);
                query.Parameters.AddWithValue(state.Id);
                query.Parameters.AddWithValue(ack.DraftId);
                query.Parameters.AddWithValue(ack.DraftRevision);
                query.Parameters.AddWithValue(character.CandidateId);
                query.Parameters.AddWithValue(character.CharacterId);
                await query.ExecuteNonQueryAsync(ct);
            }
            // Reserve the ordinary campaign command ID too. The private batch ack is not a public CampaignAck.
            var command = new CampaignCommand(ack.CommandId, state.Revision, CampaignAction.CreateCharacter);
            await Commit(next, actor, command, new("generation-confirmation:" + receipt.Fingerprint, new(ack.CommandId)), ct);
        }

        public async Task SaveCheckpoint(CampaignState saved, TableCheckpoint metadata, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("INSERT INTO campaign_checkpoints VALUES ($1,$2,$3::jsonb,$4::jsonb) ON CONFLICT DO NOTHING", connection, tx);
            query.Parameters.AddWithValue(state.Id); query.Parameters.AddWithValue(saved.Revision); query.Parameters.AddWithValue(PostgresStore.Json(metadata)); query.Parameters.AddWithValue(PostgresStore.Json(saved));
            await query.ExecuteNonQueryAsync(ct);
            await using var prune = new NpgsqlCommand("DELETE FROM campaign_checkpoints WHERE campaign_id=$1 AND revision < (SELECT min(revision) FROM (SELECT revision FROM campaign_checkpoints WHERE campaign_id=$1 ORDER BY revision DESC LIMIT $2) kept)", connection, tx);
            prune.Parameters.AddWithValue(state.Id); prune.Parameters.AddWithValue(CampaignRetention.Checkpoints); await prune.ExecuteNonQueryAsync(ct);
        }
        public async Task<CampaignState?> ReadCheckpoint(long revision, CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT state::text FROM campaign_checkpoints WHERE campaign_id=$1 AND revision=$2", connection, tx);
            query.Parameters.AddWithValue(state.Id); query.Parameters.AddWithValue(revision); var value = await query.ExecuteScalarAsync(ct); return value is null ? null : CampaignRetention.RequireKnownSchema(PostgresStore.Parse<CampaignState>(value));
        }
        public async Task<TableCheckpoint[]> Checkpoints(CancellationToken ct)
        {
            await using var query = new NpgsqlCommand("SELECT metadata::text FROM campaign_checkpoints WHERE campaign_id=$1 ORDER BY revision DESC LIMIT $2", connection, tx);
            query.Parameters.AddWithValue(state.Id); query.Parameters.AddWithValue(CampaignRetention.Checkpoints); var rows = new List<TableCheckpoint>(); await using var reader = await query.ExecuteReaderAsync(ct);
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
            await using var oldest = new NpgsqlCommand("SELECT min(revision) FROM campaign_checkpoints WHERE campaign_id=$1", connection, tx);
            oldest.Parameters.AddWithValue(next.Id);
            var (stored, archived) = CampaignRetention.Trim(next, await oldest.ExecuteScalarAsync(ct) as long?);
            if (archived.Length > 0)
            {
                await using var archive = new NpgsqlCommand("INSERT INTO campaign_combat_events SELECT $1,* FROM unnest($2::text[],$3::bigint[],$4::jsonb[]) ON CONFLICT DO NOTHING", connection, tx);
                archive.Parameters.AddWithValue(next.Id); archive.Parameters.AddWithValue(archived.Select(a => a.EncounterId).ToArray());
                archive.Parameters.AddWithValue(archived.Select(a => a.Event.Sequence).ToArray());
                archive.Parameters.AddWithValue(NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Jsonb, archived.Select(a => PostgresStore.Json(a.Event)).ToArray());
                await archive.ExecuteNonQueryAsync(ct);
            }
            await using var command = new NpgsqlCommand("""
                UPDATE app_campaigns SET state=@state::jsonb WHERE id=@campaign;
                INSERT INTO campaign_receipts VALUES (@campaign,@actor,@command,@receipt::jsonb);
                INSERT INTO campaign_events VALUES (@event,@campaign,@sequence,@actor,@command,@rules,@gameTime,@audit::jsonb);
                INSERT INTO campaign_outbox VALUES (@event,@campaign,NULL);
                """, connection, tx);
            command.Parameters.AddWithValue("state", PostgresStore.Json(stored)); command.Parameters.AddWithValue("campaign", next.Id);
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
