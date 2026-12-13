using Npgsql;

namespace QueryMind.Commerce;

public sealed record Result(string[] Columns, List<object?[]> Rows)
{
    public bool Truncated { get; init; }
    public int? AffectedRows { get; init; }
}
public sealed record Column(string Table, string Name, string Type);
public sealed class WriteApprovalRequiredException() : Exception("write_approval_required");
// The database a request works on: the synthetic demo, or the database connected to the request's workspace.
public sealed record SourceInfo(bool Demo, string Name, string Database, string Schema, string? Host, int? Port)
{
    public static readonly SourceInfo Commerce = new(true, "Commerce demo", "querymind_demo", "commerce", null, null);
}
public sealed class CommerceDb(IConfiguration config, IHttpContextAccessor? http = null, UserDatabases? users = null)
{
    private static readonly SemaphoreSlim Slots = new(5);
    private const int MaxRows = 1000, MaxBytes = 2097152;
    private SourceInfo? source;
    private string? userConnection;
    public async Task<SourceInfo> Source(CancellationToken ct)
    {
        if (source != null) return source;
        var registration = users != null && UserDatabases.CurrentWorkspace(http?.HttpContext) is { } workspace ? await users.Find(workspace, ct) : null;
        if (registration == null) return source = SourceInfo.Commerce;
        userConnection = await users!.ConnectionString(registration, ct);
        return source = new(false, registration.Name, registration.Database, registration.Schema, registration.Host, registration.Port);
    }
    private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
    // Demo reads use qm_reader; only user-approved writes use qm_writer, which owns the commerce schema and has no other privileges.
    // A connected database uses the login the user gave for both, inside a read-only transaction until the user confirms a change.
    private async Task<NpgsqlConnection> OpenTarget(CancellationToken ct, bool write = false)
    {
        var current = await Source(ct);
        if (!current.Demo) return await UserDatabases.Open(userConnection!, ct);
        var target = new NpgsqlConnectionStringBuilder(config[write ? "DEMO_WRITER_DATABASE_CONNECTION_STRING" : "DEMO_DATABASE_CONNECTION_STRING"]);
        if (write && string.IsNullOrEmpty(target.Host)) throw new ArgumentException("writes_not_configured");
        if (target.Username != (write ? "qm_writer" : "qm_reader") || target.Database != "querymind_demo") throw new InvalidOperationException("target_unavailable");
        target.MaxPoolSize = 5;
        var db = new NpgsqlConnection(target.ConnectionString);
        await db.OpenAsync(ct);
        return db;
    }
    public async Task<List<Column>> Schema(CancellationToken ct)
    {
        var current = await Source(ct);
        await using var db = await OpenTarget(ct);
        await using var cmd = new NpgsqlCommand("SELECT table_name,column_name,data_type FROM information_schema.columns WHERE table_schema=$1 ORDER BY table_name,ordinal_position LIMIT 5000", db);
        cmd.Parameters.AddWithValue(current.Schema);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var columns = new List<Column>();
        while (await reader.ReadAsync(ct)) columns.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        return columns;
    }
    // Distinct values of short, low-cardinality text columns ("customers.city" → Istanbul, London…), cached for ten minutes.
    private static (DateTime Expires, Dictionary<string, string[]> Values)? categorical;
    private static readonly SemaphoreSlim CategoricalGate = new(1);
    // Only the synthetic demo shares stored values with the model; a connected database shares its schema alone.
    public async Task<IReadOnlyDictionary<string, string[]>> CategoricalValues(CancellationToken ct)
    {
        if (!(await Source(ct)).Demo) return new Dictionary<string, string[]>();
        if (categorical is { } cached && cached.Expires > DateTime.UtcNow) return cached.Values;
        await CategoricalGate.WaitAsync(ct);
        try
        {
            if (categorical is { } again && again.Expires > DateTime.UtcNow) return again.Values;
            var values = new Dictionary<string, string[]>();
            var schema = await Schema(ct);
            await using var db = await OpenTarget(ct);
            foreach (var column in schema.Where(c => c.Type is "text" or "character varying" or "character"))
            {
                await using var cmd = new NpgsqlCommand($"SELECT DISTINCT {Quote(column.Name)}::text FROM commerce.{Quote(column.Table)} WHERE {Quote(column.Name)} IS NOT NULL AND length({Quote(column.Name)}) <= 60 LIMIT 101", db) { CommandTimeout = 5 };
                var found = new List<string>();
                await using (var reader = await cmd.ExecuteReaderAsync(ct))
                    while (await reader.ReadAsync(ct)) found.Add(reader.GetString(0));
                if (found.Count is > 0 and <= 100) values[column.Table + "." + column.Name] = [.. found];
            }
            categorical = (DateTime.UtcNow.AddMinutes(10), values);
            return values;
        }
        finally { CategoricalGate.Release(); }
    }
    public async Task<Result> Relationships(CancellationToken ct)
    {
        var result = new Result(["table", "column", "target", "key"], []);
        foreach (var r in await Relations(ct)) result.Rows.Add([r.Table, r.Column, r.Target, r.Key]);
        return result;
    }
    private static readonly Relation[] ViewRelations = [new("sales", "id", "orders", "id"), new("sales", "customer_id", "customers", "id")];
    public async Task<List<Relation>> Relations(CancellationToken ct)
    {
        const string sql = """
            SELECT c.relname,a.attname,p.relname,b.attname
            FROM pg_catalog.pg_constraint k
            JOIN pg_catalog.pg_class c ON c.oid=k.conrelid
            JOIN pg_catalog.pg_class p ON p.oid=k.confrelid
            JOIN pg_catalog.pg_attribute a ON a.attrelid=c.oid AND a.attnum=k.conkey[1]
            JOIN pg_catalog.pg_attribute b ON b.attrelid=p.oid AND b.attnum=k.confkey[1]
            JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
            WHERE k.contype='f' AND n.nspname=$1 ORDER BY 1,2
            """;
        var current = await Source(ct);
        await using var db = await OpenTarget(ct);
        await using var cmd = new NpgsqlCommand(sql, db);
        cmd.Parameters.AddWithValue(current.Schema);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var relations = new List<Relation>();
        while (await reader.ReadAsync(ct)) relations.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        // Views carry no constraints; commerce.sales passes orders.id and orders.customer_id through unchanged (infrastructure/database/demo.sql).
        if (current.Demo) relations.AddRange(ViewRelations);
        return relations;
    }

    // Size, version and the tables of the current schema with estimated row counts, for the overview of any database.
    public async Task<object> Summary(CancellationToken ct)
    {
        var current = await Source(ct);
        await using var db = await OpenTarget(ct);
        await using var cmd = new NpgsqlCommand("""
            SELECT c.relname, c.relkind::text, GREATEST(c.reltuples,0)::bigint, pg_total_relation_size(c.oid),
              (SELECT count(*)::int FROM pg_attribute a WHERE a.attrelid=c.oid AND a.attnum>0 AND NOT a.attisdropped)
            FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname=$1 AND c.relkind IN ('r','v','m','p','f') AND has_table_privilege(c.oid,'SELECT')
            ORDER BY 4 DESC, 1 LIMIT 500
            """, db);
        cmd.Parameters.AddWithValue(current.Schema);
        var tables = new List<object>();
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                tables.Add(new { name = reader.GetString(0), kind = reader.GetString(1) switch { "v" => "view", "m" => "materialized view", "f" => "foreign table", _ => "table" }, rows = reader.GetInt64(2), bytes = reader.GetInt64(3), columns = reader.GetInt32(4) });
        await using var info = new NpgsqlCommand("SELECT pg_database_size(current_database()), current_setting('server_version')", db);
        await using var row = await info.ExecuteReaderAsync(ct);
        await row.ReadAsync(ct);
        return new { demo = current.Demo, name = current.Name, database = current.Database, schema = current.Schema, host = current.Host, port = current.Port, size = row.GetInt64(0), version = row.GetString(1), tables };
    }
    // Any SQL is accepted. It first runs as qm_reader in a read-only transaction: PostgreSQL itself refuses every statement that would
    // change data or schema (SQLSTATE 25006), nothing is changed, and the caller must get the user's approval before ExecuteApproved.
    public Task<Result> Execute(string sql, CancellationToken ct) => Run(sql, explain: false, write: false, ct);
    public Task<Result> Explain(string sql, CancellationToken ct) => Run(sql, explain: true, write: false, ct);
    // Only for SQL the user explicitly confirmed; runs as qm_writer in a committed transaction.
    public Task<Result> ExecuteApproved(string sql, CancellationToken ct) => Run(sql, explain: false, write: true, ct);
    public async Task<bool> Writes(string sql, CancellationToken ct)
    {
        try { await Execute(sql, ct); return false; }
        catch (WriteApprovalRequiredException) { return true; }
    }
    // Checks SQL without changing anything; the model learns whether it reads or writes and the shape of a read, never row values.
    public async Task<object> Validate(string sql, CancellationToken ct)
    {
        try
        {
            var r = await Execute(sql, ct);
            return new { valid = true, kind = "read", columns = r.Columns, rows = r.Rows.Count, truncated = r.Truncated };
        }
        catch (WriteApprovalRequiredException)
        {
            return new { valid = true, kind = "write", note = "This SQL changes data or schema. It never runs automatically: the user must confirm it in a dialog first." };
        }
    }
    private async Task<Result> Run(string sql, bool explain, bool write, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sql) || sql.Length > 100000) throw new ArgumentException("invalid_sql");
        var current = await Source(ct);
        if (!write && !current.Demo && SqlSafety.NeedsApproval(sql)) throw new WriteApprovalRequiredException();
        if (!await Slots.WaitAsync(TimeSpan.FromSeconds(2), ct)) throw new ArgumentException("database_busy");
        try
        {
            await using var db = await OpenTarget(ct, write);
            await using var tx = await db.BeginTransactionAsync(ct);
            // Session-level settings survive a COMMIT inside the user's SQL; the pool resets them when the connection is returned.
            await using (var limits = new NpgsqlCommand($"SET TRANSACTION {(write ? "READ WRITE" : "READ ONLY")}; SET search_path={Quote(current.Schema)},public; SET statement_timeout='{(write ? 60 : 30)}s'; SET lock_timeout='5s'", db, tx))
                await limits.ExecuteNonQueryAsync(ct);
            Result result;
            try
            {
                await using var cmd = new NpgsqlCommand(explain ? "EXPLAIN (FORMAT TEXT, COSTS TRUE) " + sql : sql, db, tx) { CommandTimeout = write ? 70 : 40 };
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                result = await Read(reader, ct);
            }
            catch (PostgresException e) when (!write && e.SqlState == PostgresErrorCodes.ReadOnlySqlTransaction) { throw new WriteApprovalRequiredException(); }
            if (write)
            {
                if (current.Demo) categorical = null; // approved changes may add or remove stored values
                // SQL that issued its own COMMIT or ROLLBACK has already ended this transaction.
                try { await tx.CommitAsync(ct); } catch (InvalidOperationException) { }
            }
            return result;
        }
        finally { Slots.Release(); }
    }
    // Returns the last result set of a script, capped for the browser, or the affected row count when there is none.
    private static async Task<Result> Read(NpgsqlDataReader reader, CancellationToken ct)
    {
        Result? last = null;
        do
        {
            if (reader.FieldCount == 0) continue;
            var result = new Result(Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray(), []);
            var bytes = 0;
            while (await reader.ReadAsync(ct))
            {
                if (result.Rows.Count >= MaxRows || bytes > MaxBytes) { result = result with { Truncated = true }; break; }
                var row = new object?[reader.FieldCount];
                for (var i = 0; i < row.Length; i++) row[i] = Cell(reader, i);
                bytes += System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(row).Length;
                result.Rows.Add(row);
            }
            last = result;
        } while (await reader.NextResultAsync(ct));
        int? affected = reader.RecordsAffected >= 0 ? reader.RecordsAffected : null;
        return (last ?? new Result(["affected_rows"], [[affected ?? 0]])) with { AffectedRows = affected };
    }
    // Arbitrary SQL can return types without a JSON form; those are sent as text.
    private static object? Cell(NpgsqlDataReader reader, int i)
    {
        if (reader.IsDBNull(i)) return null;
        object value;
        try { value = reader.GetValue(i); }
        catch (Exception e) when (e is InvalidCastException or NotSupportedException) { return reader.GetProviderSpecificValue(i)?.ToString(); }
        return value is string or bool or byte or short or int or long or float or double or decimal or Guid or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan
            or string[] or int[] or long[] or decimal[] or double[] or bool[] ? value : value.ToString();
    }
}
