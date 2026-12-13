using Npgsql;

namespace QueryMind.Commerce;

public sealed record Result(string[] Columns, List<object?[]> Rows);
public sealed record Column(string Table, string Name, string Type);
public sealed class CommerceDb(IConfiguration config)
{
    private static readonly SemaphoreSlim Slots = new(5);
    private NpgsqlConnection OpenTarget()
    {
        var target = new NpgsqlConnectionStringBuilder(config["DEMO_DATABASE_CONNECTION_STRING"]);
        if (target.Username != "qm_reader" || target.Database != "querymind_demo") throw new InvalidOperationException("target_unavailable");
        target.MaxPoolSize = 5;
        return new(target.ConnectionString);
    }
    public async Task<List<Column>> Schema(CancellationToken ct)
    {
        await using var db = OpenTarget();
        await db.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand("SELECT table_name,column_name,data_type FROM information_schema.columns WHERE table_schema='commerce' AND table_name=ANY($1) ORDER BY table_name,ordinal_position", db);
        cmd.Parameters.AddWithValue(new[] { "customers", "categories", "products", "suppliers", "orders", "order_items", "payments", "shipments", "inventory_movements", "returns", "discounts", "sales" });
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var columns = new List<Column>();
        while (await reader.ReadAsync(ct)) columns.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        return columns;
    }
    public async Task<Result> Relationships(CancellationToken ct)
    {
        var result = new Result(["table", "column", "target", "key"], []);
        foreach (var r in await Relations(ct)) result.Rows.Add([r.Table, r.Column, r.Target, r.Key]);
        return result;
    }
    // Compiles against the live schema and foreign keys, which bound the joins the gateway accepts.
    public async Task<string> Compile(string sql, CancellationToken ct) => Gateway.Compile(sql, await Schema(ct), relations: await Relations(ct));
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
            WHERE k.contype='f' AND c.relnamespace='commerce'::regnamespace ORDER BY 1,2
            """;
        await using var db = OpenTarget();
        await db.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, db);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var relations = new List<Relation>();
        while (await reader.ReadAsync(ct)) relations.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        // Views carry no constraints; commerce.sales passes orders.id and orders.customer_id through unchanged (infrastructure/database/demo.sql).
        relations.AddRange(ViewRelations);
        return relations;
    }
    public async Task<Result> Execute(string sql, CancellationToken ct)
        => await Run(sql, false, ct);
    public async Task<Result> Explain(string sql, CancellationToken ct)
        => await Run(sql, true, ct);
    private async Task<Result> Run(string sql, bool explain, CancellationToken ct)
    {
        if (!await Slots.WaitAsync(TimeSpan.FromSeconds(2), ct)) throw new ArgumentException("database_busy");
        try
        {
            var validated = await Compile(sql, ct);
            await using var db = OpenTarget();
            await db.OpenAsync(ct);
            await using var tx = await db.BeginTransactionAsync(ct);
            await using var limits = new NpgsqlCommand("SET TRANSACTION READ ONLY; SET LOCAL search_path=pg_catalog; SET LOCAL statement_timeout='8s'; SET LOCAL lock_timeout='1s'", db, tx);
            await limits.ExecuteNonQueryAsync(ct);
            await using var cmd = new NpgsqlCommand(explain ? "EXPLAIN (FORMAT TEXT, COSTS TRUE) " + validated : validated, db, tx) { CommandTimeout = 10 };
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var result = new Result(Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray(), []);
            int bytes = 0;
            while (await reader.ReadAsync(ct))
            {
                var row = new object?[reader.FieldCount];
                for (int i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                bytes += System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(row).Length;
                if (bytes > 2097152 || result.Rows.Count >= 1000) throw new ArgumentException("result_limit");
                result.Rows.Add(row);
            }
            return result;
        }
        finally { Slots.Release(); }
    }
}
