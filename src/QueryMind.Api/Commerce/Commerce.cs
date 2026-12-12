using System.Text.RegularExpressions;
using Npgsql;

namespace QueryMind.Commerce;

public sealed record Result(string[] Columns, List<object?[]> Rows);
public sealed record Column(string Table, string Name, string Type);
public static partial class Gateway
{
    public const string Monthly = "SELECT to_char(ordered_on,'YYYY-MM') AS month, sum(net) AS revenue, count(*) AS orders FROM commerce.sales GROUP BY 1 ORDER BY 1";
    public const string Totals = "SELECT sum(net) AS revenue, count(*) AS orders, round(avg(net),2) AS average, sum(refunds) AS refunds FROM commerce.sales";
    public const string Cities = "SELECT c.city, sum(s.net) AS revenue FROM commerce.sales s JOIN commerce.customers c ON c.id=s.customer_id GROUP BY c.city ORDER BY revenue DESC";
    public const string Recent = "SELECT id, ordered_on, customer_id, net FROM commerce.sales ORDER BY id DESC LIMIT 8";
    public static readonly string[] Templates = AnalysisTemplates.Queries.Append(Totals).Distinct().ToArray();
    [GeneratedRegex(@"\ASELECT\s+(?<cols>\*|[a-z_][a-z_0-9]*(?:\s*,\s*[a-z_][a-z_0-9]*)*)\s+FROM\s+(?:commerce\.)?(?<table>[a-z_][a-z_0-9]*)(?:\s+ORDER\s+BY\s+(?<sort>[a-z_][a-z_0-9]*)(?:\s+(?<dir>ASC|DESC))?)?(?:\s+LIMIT\s+(?<limit>[0-9]{1,4}))?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Projection();
    public static string Compile(string sql, IReadOnlyList<Column> schema, bool allowTemplates = true, string targetSchema = "commerce")
    {
        if (string.IsNullOrWhiteSpace(sql) || sql.Length > 12000) throw new ArgumentException("sql_rejected");
        sql = sql.Trim();
        if (sql.EndsWith(';')) sql = sql[..^1].TrimEnd();
        var fixedQuery = Templates.FirstOrDefault(t => t == sql);
        if (allowTemplates && fixedQuery != null) return fixedQuery;
        var m = Projection().Match(sql);
        if (!m.Success) throw new ArgumentException("sql_rejected");
        string Value(string key) => m.Groups[key].Value.ToLowerInvariant();
        var table = Value("table");
        var available = schema.Where(c => c.Table == table).Select(c => c.Name).ToArray();
        var fields = Value("cols") == "*" ? available : Value("cols").Split(',', StringSplitOptions.TrimEntries);
        var sort = Value("sort");
        if (fields.Length == 0 || fields.Length > 32 || fields.Any(f => !available.Contains(f)) || sort.Length > 0 && !available.Contains(sort))
            throw new ArgumentException("unknown_field");
        var limit = int.TryParse(Value("limit"), out var n) ? Math.Min(1000, n) : 100;
        var order = sort.Length == 0 ? "" : $" ORDER BY \"{sort}\" {(Value("dir") == "desc" ? "DESC" : "ASC")}";
        static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
        if (!Regex.IsMatch(targetSchema, @"\A[a-z][a-z0-9_]{0,62}\z", RegexOptions.CultureInvariant)) throw new ArgumentException("invalid_schema");
        return $"SELECT {string.Join(", ", fields.Select(Quote))} FROM {targetSchema}.{Quote(table)}{order} LIMIT {limit}";
    }
}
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
        var result = new Result(["table", "column", "target", "key"], []);
        while (await reader.ReadAsync(ct)) result.Rows.Add([reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)]);
        return result;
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
            var validated = Gateway.Compile(sql, await Schema(ct));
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
