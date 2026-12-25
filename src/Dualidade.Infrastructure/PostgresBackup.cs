using System.IO.Compression;
using System.Text;
using Npgsql;

namespace Dualidade.Infrastructure;

// Cópia lógica completa pelo próprio aplicativo: o PostgreSQL embutido do desenvolvimento não traz pg_dump.
// Um único instantâneo consistente, sem bloquear a mesa. A restauração só aceita banco vazio e nunca sobrescreve.
public sealed class PostgresBackup(NpgsqlDataSource source)
{
    private const string ManifestEntry = "manifest.json";
    public sealed record TableCopy(string Name, string[] Columns, long Rows);
    public sealed record MigrationMark(int Version, string Checksum);
    public sealed record Manifest(int Format, DateTimeOffset TakenAt, MigrationMark[] Migrations, TableCopy[] Tables);

    public async Task<Manifest> Save(string path, CancellationToken ct = default)
    {
        var partial = path + ".partial";
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var tables = new List<TableCopy>();
        Manifest manifest;
        await using (var file = new FileStream(partial, FileMode.CreateNew))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
        {
            foreach (var name in await TablesByDependency(connection, tx, ct))
            {
                var columns = await Columns(connection, tx, name, ct);
                await using (var count = new NpgsqlCommand($"SELECT count(*) FROM {Quote(name)}", connection, tx))
                    tables.Add(new(name, columns, (long)(await count.ExecuteScalarAsync(ct))!));
                await using var entry = zip.CreateEntry("tables/" + name + ".copy").Open();
                await using var writer = new StreamWriter(entry, new UTF8Encoding(false));
                using var reader = await connection.BeginTextExportAsync($"COPY {Quote(name)} ({List(columns)}) TO STDOUT", ct);
                await Pump(reader, writer, ct);
            }
            manifest = new(1, DateTimeOffset.UtcNow, await Marks(connection, tx, ct), tables.ToArray());
            await using var last = new StreamWriter(zip.CreateEntry(ManifestEntry).Open(), new UTF8Encoding(false));
            await last.WriteAsync(PostgresStore.Json(manifest));
        }
        // Só recebe o nome final depois de completo: arquivo interrompido nunca parece um backup bom.
        File.Move(partial, path);
        return manifest;
    }

    public async Task<Manifest> Restore(string path, CancellationToken ct = default)
    {
        using var zip = ZipFile.OpenRead(path);
        Manifest manifest;
        using (var reader = new StreamReader((zip.GetEntry(ManifestEntry) ?? throw new InvalidOperationException("backup_manifest_missing")).Open()))
            manifest = PostgresStore.Parse<Manifest>(await reader.ReadToEndAsync(ct));
        if (manifest.Format != 1 || manifest.Migrations.Length == 0) throw new InvalidOperationException("backup_format_unsupported");
        await using (var connection = await source.OpenConnectionAsync(ct))
        await using (var empty = new NpgsqlCommand("SELECT count(*) FROM pg_tables WHERE schemaname='public'", connection))
            if ((long)(await empty.ExecuteScalarAsync(ct))! != 0) throw new InvalidOperationException("backup_target_not_empty");
        // Volta ao esquema da época, carrega e só então aplica as migrações mais novas sobre os dados.
        var store = new PostgresStore(source);
        await store.Migrate(ct, manifest.Migrations.Max(m => m.Version));
        await using (var connection = await source.OpenConnectionAsync(ct))
        await using (var tx = await connection.BeginTransactionAsync(ct))
        {
            if (!(await Marks(connection, tx, ct)).SequenceEqual(manifest.Migrations)) throw new InvalidOperationException("backup_migrations_mismatch");
            foreach (var table in manifest.Tables)
            {
                if (!(await Columns(connection, tx, table.Name, ct)).SequenceEqual(table.Columns)) throw new InvalidOperationException("backup_columns_mismatch");
                using (var reader = new StreamReader((zip.GetEntry("tables/" + table.Name + ".copy") ?? throw new InvalidOperationException("backup_table_missing")).Open(), new UTF8Encoding(false, true)))
                await using (var writer = await connection.BeginTextImportAsync($"COPY {Quote(table.Name)} ({List(table.Columns)}) FROM STDIN", ct))
                    await Pump(reader, writer, ct);
                await using var count = new NpgsqlCommand($"SELECT count(*) FROM {Quote(table.Name)}", connection, tx);
                if ((long)(await count.ExecuteScalarAsync(ct))! != table.Rows) throw new InvalidOperationException("backup_row_count_mismatch");
            }
            await tx.CommitAsync(ct);
        }
        await store.Migrate(ct);
        return manifest;
    }

    private static async Task Pump(TextReader reader, TextWriter writer, CancellationToken ct)
    {
        var buffer = new char[1 << 16]; int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), ct)) > 0) await writer.WriteAsync(buffer.AsMemory(0, read), ct);
    }
    private static async Task<MigrationMark[]> Marks(NpgsqlConnection connection, NpgsqlTransaction tx, CancellationToken ct)
    {
        await using var query = new NpgsqlCommand("SELECT version,checksum FROM schema_migrations ORDER BY version", connection, tx);
        var marks = new List<MigrationMark>(); await using var rows = await query.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct)) marks.Add(new(rows.GetInt32(0), rows.GetString(1)));
        return marks.ToArray();
    }
    private static async Task<string[]> Columns(NpgsqlConnection connection, NpgsqlTransaction tx, string table, CancellationToken ct)
    {
        await using var query = new NpgsqlCommand("SELECT column_name::text FROM information_schema.columns WHERE table_schema='public' AND table_name=$1 AND is_generated='NEVER' ORDER BY ordinal_position", connection, tx);
        query.Parameters.AddWithValue(table); return await Strings(query, ct);
    }
    // Tabelas referenciadas antes das que as referenciam, para as chaves estrangeiras valerem durante a carga.
    private static async Task<string[]> TablesByDependency(NpgsqlConnection connection, NpgsqlTransaction tx, CancellationToken ct)
    {
        await using var names = new NpgsqlCommand("SELECT tablename::text FROM pg_tables WHERE schemaname='public' AND tablename<>'schema_migrations' ORDER BY tablename", connection, tx);
        var pending = (await Strings(names, ct)).ToList();
        var links = new List<(string Child, string Parent)>();
        await using (var query = new NpgsqlCommand("SELECT c.relname::text,p.relname::text FROM pg_constraint k JOIN pg_class c ON c.oid=k.conrelid JOIN pg_class p ON p.oid=k.confrelid WHERE k.contype='f' AND c.oid<>p.oid AND c.relnamespace='public'::regnamespace", connection, tx))
        await using (var rows = await query.ExecuteReaderAsync(ct))
            while (await rows.ReadAsync(ct)) links.Add((rows.GetString(0), rows.GetString(1)));
        var ordered = new List<string>();
        while (pending.Count > 0)
        {
            var ready = pending.Where(t => !links.Any(l => l.Child == t && pending.Contains(l.Parent))).ToArray();
            if (ready.Length == 0) throw new InvalidOperationException("backup_circular_references");
            ordered.AddRange(ready); pending.RemoveAll(ready.Contains);
        }
        return ordered.ToArray();
    }
    private static async Task<string[]> Strings(NpgsqlCommand query, CancellationToken ct)
    {
        var values = new List<string>(); await using var rows = await query.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct)) values.Add(rows.GetString(0));
        return values.ToArray();
    }
    private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    private static string List(string[] columns) => string.Join(",", columns.Select(Quote));
}
