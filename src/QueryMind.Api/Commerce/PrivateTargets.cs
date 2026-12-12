using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QueryMind.Data;
namespace QueryMind.Commerce;

public sealed class TargetRegistration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public required string Name { get; set; }
    public required string Endpoint { get; set; }
    public required string EncryptedLogin { get; set; }
}
public sealed record TargetInput(string Name, string Endpoint, string Username, string Password);
public sealed record PrivateEndpoint(string Id, string Address, int Port, string Database, string Schema);
public sealed class PrivateTargets(IConfiguration config, IHostEnvironment env, Store store)
{
    public bool Enabled => env.IsDevelopment() && config["ENABLE_CUSTOM_DATABASE_CONNECTIONS"] == "true" && Key()?.Length == 32;
    private byte[]? Key() => Convert.TryFromBase64String(config["DATA_ENCRYPTION_KEY"] ?? "", new byte[32], out var count) && count == 32 ? Convert.FromBase64String(config["DATA_ENCRYPTION_KEY"]!) : null;
    public static bool PublicV4(string address)
    {
        if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || ip.ToString() != address) return false;
        var b = ip.GetAddressBytes();
        return b[0] is > 0 and < 224 and not 10 and not 127 && !(b[0] == 169 && b[1] == 254) &&
            !(b[0] == 172 && b[1] is >= 16 and <= 31) && !(b[0] == 192 && b[1] is 168 or 0 or 2 or 88) &&
            !(b[0] == 100 && b[1] is >= 64 and <= 127) && !(b[0] == 198 && b[1] is 18 or 19 or 51) && !(b[0] == 203 && b[1] == 0);
    }
    public PrivateEndpoint[] Endpoints()
    {
        if (!Enabled) return [];
        var appDatabase = new NpgsqlConnectionStringBuilder(config["APP_DATABASE_CONNECTION_STRING"]).Database;
        return (config.GetSection("PrivateEndpoints").Get<PrivateEndpoint[]>() ?? []).Where(x => PublicV4(x.Address) &&
            x.Port is > 0 and <= 65535 && x.Database != appDatabase && x.Database is not ("postgres" or "template0" or "template1" or "querymind_demo") &&
            Regex.IsMatch(x.Schema, @"\A[a-z][a-z0-9_]{0,62}\z") && !x.Schema.StartsWith("pg_") && x.Schema != "information_schema").ToArray();
    }
    private string Seal(Guid id, TargetInput input)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(new[] { input.Username, input.Password });
        try
        {
            var nonce = RandomNumberGenerator.GetBytes(12); var tag = new byte[16]; var ciphertext = new byte[plain.Length];
            using var aes = new AesGcm(Key()!, 16);
            aes.Encrypt(nonce, plain, ciphertext, tag, id.ToByteArray());
            return Convert.ToBase64String([.. nonce, .. tag, .. ciphertext]);
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    private async Task<NpgsqlConnection> Open(TargetRegistration registration, CancellationToken ct)
    {
        var endpoint = Endpoints().SingleOrDefault(e => e.Id == registration.Endpoint) ?? throw new ArgumentException("target_disabled");
        var blob = Convert.FromBase64String(registration.EncryptedLogin);
        var plain = new byte[blob.Length - 28];
        using var aes = new AesGcm(Key()!, 16);
        aes.Decrypt(blob.AsSpan(0, 12), blob.AsSpan(28), blob.AsSpan(12, 16), plain, registration.Id.ToByteArray());
        NpgsqlConnection db;
        try
        {
            var credentials = JsonSerializer.Deserialize<string[]>(plain)!;
            // A literal address pins the destination. VerifyFull requires an IP SAN for that address.
            var cs = new NpgsqlConnectionStringBuilder { Host = endpoint.Address, Port = endpoint.Port, Database = endpoint.Database, Username = credentials[0], Password = credentials[1], SslMode = SslMode.VerifyFull, Pooling = false, Timeout = 4, CommandTimeout = 5, Options = "-c default_transaction_read_only=on -c statement_timeout=5000 -c search_path=pg_catalog" };
            db = new(cs.ConnectionString);
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
        try
        {
            await db.OpenAsync(ct);
            const string check = """
              SELECT NOT (r.rolsuper OR r.rolcreatedb OR r.rolcreaterole OR r.rolreplication OR r.rolbypassrls)
               AND d.datdba<>r.oid AND NOT has_database_privilege(current_user,current_database(),'CREATE')
               AND NOT EXISTS (SELECT 1 FROM pg_auth_members WHERE member=r.oid)
               AND NOT EXISTS (SELECT 1 FROM pg_namespace n WHERE has_schema_privilege(current_user,n.oid,'CREATE'))
               AND NOT EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname=$1 AND (c.relowner=r.oid OR has_table_privilege(current_user,c.oid,'INSERT,UPDATE,DELETE,TRUNCATE,TRIGGER')))
               FROM pg_roles r,pg_database d WHERE r.rolname=current_user AND d.datname=current_database()
              """;
            await using var cmd = new NpgsqlCommand(check, db); cmd.Parameters.AddWithValue(endpoint.Schema);
            if (await cmd.ExecuteScalarAsync(ct) is not true) throw new ArgumentException("read_only_role_required");
            return db;
        }
        catch { await db.DisposeAsync(); throw; }
    }
    public async Task<IResult> Register(Guid workspaceId, TargetInput input, CancellationToken ct)
    {
        if (!Enabled) return Results.NotFound();
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 80 || string.IsNullOrEmpty(input.Username) || input.Username.Length > 63 || string.IsNullOrEmpty(input.Password) || input.Password.Length > 500) return Results.BadRequest();
        var item = new TargetRegistration { WorkspaceId = workspaceId, Name = input.Name, Endpoint = input.Endpoint, EncryptedLogin = "" };
        item.EncryptedLogin = Seal(item.Id, input);
        await using var db = await Open(item, ct);
        store.Add(item); await store.SaveChangesAsync(ct); return Results.Ok(new { item.Id, item.Name, item.Endpoint });
    }
    public async Task<IResult> Read(Guid workspaceId, Guid id, string? sql, CancellationToken ct)
    {
        if (!Enabled) return Results.NotFound();
        var item = await store.Set<TargetRegistration>().SingleOrDefaultAsync(x => x.WorkspaceId == workspaceId && x.Id == id, ct);
        if (item == null) return Results.NotFound();
        var endpoint = Endpoints().Single(e => e.Id == item.Endpoint);
        await using var db = await Open(item, ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var metadata = new NpgsqlCommand("""
            SELECT c.relname,a.attname,t.typname FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
            JOIN pg_attribute a ON a.attrelid=c.oid JOIN pg_type t ON t.oid=a.atttypid
            WHERE n.nspname=$1 AND c.relkind='r' AND NOT c.relrowsecurity AND NOT c.relhassubclass
            AND a.attnum>0 AND NOT a.attisdropped AND a.attgenerated='' AND t.typnamespace='pg_catalog'::regnamespace
            AND c.relname ~ '^[a-z][a-z0-9_]*$' AND a.attname ~ '^[a-z][a-z0-9_]*$'
            AND t.typname IN ('int2','int4','int8','float4','float8','bool','date','timestamp','timestamptz','uuid')
            AND has_table_privilege(current_user,c.oid,'SELECT') ORDER BY 1,a.attnum LIMIT 1000
            """, db, tx);
        metadata.Parameters.AddWithValue(endpoint.Schema);
        var schema = new List<Column>();
        await using (var reader = await metadata.ExecuteReaderAsync(ct)) { while (await reader.ReadAsync(ct)) schema.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2))); }
        if (sql == null) return Results.Ok(schema);
        var query = Gateway.Compile(sql, schema, false, endpoint.Schema);
        await using var cmd = new NpgsqlCommand(query, db, tx);
        await using var rows = await cmd.ExecuteReaderAsync(ct);
        var result = new Result(Enumerable.Range(0, rows.FieldCount).Select(rows.GetName).ToArray(), []);
        while (await rows.ReadAsync(ct))
        {
            var row = new object?[rows.FieldCount];
            for (var i = 0; i < row.Length; i++) row[i] = rows.IsDBNull(i) ? null : rows.GetValue(i);
            result.Rows.Add(row);
        }
        return Results.Ok(result);
    }
}
