using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QueryMind.Data;
namespace QueryMind.Commerce;

// A PostgreSQL database a user connected. Each one belongs to exactly one workspace, so history, saved queries, reports,
// knowledge, examples and approvals of different databases never mix; workspaces without one use the demo database.
public sealed class TargetRegistration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public required string Name { get; set; }
    public required string Host { get; set; }
    public int Port { get; set; } = 5432;
    public required string Database { get; set; }
    public required string Schema { get; set; }
    public required string SslMode { get; set; }
    public required string EncryptedLogin { get; set; }
}
public sealed record DatabaseInput(string Name, string Host, int Port, string Database, string Username, string Password, string? Schema, string? SslMode);
public sealed record SchemaChoice(string Name, int Tables);
public sealed class UserDatabases(IConfiguration config, Store store)
{
    private static readonly string[] SslModes = ["Disable", "Prefer", "Require", "VerifyCA", "VerifyFull"];
    public bool Enabled => config["ENABLE_CUSTOM_DATABASE_CONNECTIONS"] == "true" && Key() != null;
    private bool AllowPrivateHosts => config["CUSTOM_DATABASE_ALLOW_PRIVATE_HOSTS"] == "true";
    private byte[]? Key() => Convert.TryFromBase64String(config["DATA_ENCRYPTION_KEY"] ?? "", new byte[32], out var count) && count == 32 ? Convert.FromBase64String(config["DATA_ENCRYPTION_KEY"]!) : null;

    // Without CUSTOM_DATABASE_ALLOW_PRIVATE_HOSTS only public unicast addresses are reachable, so a hosted instance cannot be
    // pointed at its own network, loopback or cloud metadata services.
    public static bool PublicAddress(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var v6 = ip.GetAddressBytes();
            return (v6[0] & 0xE0) == 0x20 && !(v6[0] == 0x20 && v6[1] == 0x01 && v6[2] == 0x0d && v6[3] == 0xb8);
        }
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] is > 0 and < 224 and not 10 and not 127 && !(b[0] == 169 && b[1] == 254) &&
            !(b[0] == 172 && b[1] is >= 16 and <= 31) && !(b[0] == 192 && b[1] is 168 or 0 or 2 or 88) &&
            !(b[0] == 100 && b[1] is >= 64 and <= 127) && !(b[0] == 198 && b[1] is 18 or 19 or 51) && !(b[0] == 203 && b[1] == 0);
    }
    private static async Task<IPAddress[]> Resolve(string host, CancellationToken ct)
    {
        if (IPAddress.TryParse(host, out var literal)) return [literal];
        try { return await Dns.GetHostAddressesAsync(host, ct); }
        catch (SocketException) { throw new ArgumentException("database_host_unknown"); }
    }
    private async Task CheckDestination(string host, int port, string database, CancellationToken ct)
    {
        var addresses = await Resolve(host, ct);
        if (addresses.Length == 0) throw new ArgumentException("database_host_unknown");
        if (!AllowPrivateHosts && !addresses.All(PublicAddress)) throw new ArgumentException("private_host_blocked");
        // The application database holds identities and secrets; it can never be connected as a workspace database.
        var app = new NpgsqlConnectionStringBuilder(config["APP_DATABASE_CONNECTION_STRING"]);
        if (!string.IsNullOrEmpty(app.Host) && app.Port == port && string.Equals(app.Database, database, StringComparison.Ordinal))
        {
            var appAddresses = await Resolve(app.Host, ct);
            if (appAddresses.Any(a => addresses.Any(b => b.Equals(a))) || IPAddress.IsLoopback(appAddresses[0]) && addresses.Any(IPAddress.IsLoopback))
                throw new ArgumentException("app_database_blocked");
        }
    }
    private static void Validate(DatabaseInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 80) throw new ArgumentException("invalid_database_name");
        if (string.IsNullOrWhiteSpace(input.Host) || input.Host.Length > 253 || !(IPAddress.TryParse(input.Host, out _) || Regex.IsMatch(input.Host, @"\A[A-Za-z0-9](?:[A-Za-z0-9.-]*[A-Za-z0-9])?\z")))
            throw new ArgumentException("invalid_database_host");
        if (input.Port is < 1 or > 65535) throw new ArgumentException("invalid_database_port");
        if (string.IsNullOrWhiteSpace(input.Database) || input.Database.Length > 63 || input.Database.Contains('\0')) throw new ArgumentException("invalid_database_name");
        if (string.IsNullOrEmpty(input.Username) || input.Username.Length > 63 || input.Username.Contains('\0')) throw new ArgumentException("invalid_database_login");
        if (input.Password == null || input.Password.Length > 500 || input.Password.Contains('\0')) throw new ArgumentException("invalid_database_login");
        if (input.SslMode != null && !SslModes.Contains(input.SslMode)) throw new ArgumentException("invalid_ssl_mode");
        if (input.Schema != null && (input.Schema.Length is 0 or > 63 || input.Schema.Contains('\0'))) throw new ArgumentException("invalid_schema");
    }
    private static string Build(string host, int port, string database, string username, string password, string sslMode) => new NpgsqlConnectionStringBuilder
    {
        Host = host, Port = port, Database = database, Username = username, Password = password,
        SslMode = Enum.Parse<SslMode>(sslMode), Timeout = 8, MaxPoolSize = 3, ApplicationName = "QueryMind"
    }.ConnectionString;
    private string Seal(Guid id, string username, string password)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(new[] { username, password });
        try
        {
            var nonce = RandomNumberGenerator.GetBytes(12); var tag = new byte[16]; var ciphertext = new byte[plain.Length];
            using var aes = new AesGcm(Key()!, 16);
            aes.Encrypt(nonce, plain, ciphertext, tag, id.ToByteArray());
            return Convert.ToBase64String([.. nonce, .. tag, .. ciphertext]);
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    private string[] Unseal(TargetRegistration registration)
    {
        var blob = Convert.FromBase64String(registration.EncryptedLogin);
        var plain = new byte[blob.Length - 28];
        try
        {
            using var aes = new AesGcm(Key()!, 16);
            aes.Decrypt(blob.AsSpan(0, 12), blob.AsSpan(28), blob.AsSpan(12, 16), plain, registration.Id.ToByteArray());
            return JsonSerializer.Deserialize<string[]>(plain)!;
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    // Connects with the given login and lists the schemas it can use, with their table and view counts.
    public async Task<(string Version, List<SchemaChoice> Schemas)> Probe(DatabaseInput input, CancellationToken ct)
    {
        if (!Enabled) throw new ArgumentException("user_databases_disabled");
        Validate(input);
        await CheckDestination(input.Host, input.Port, input.Database, ct);
        await using var db = await Open(Build(input.Host, input.Port, input.Database, input.Username, input.Password, input.SslMode ?? "Prefer"), ct);
        await using var cmd = new NpgsqlCommand("""
            SELECT n.nspname, count(c.oid)::int FROM pg_namespace n
            LEFT JOIN pg_class c ON c.relnamespace=n.oid AND c.relkind IN ('r','v','m','p','f')
            WHERE n.nspname NOT LIKE 'pg\_%' AND n.nspname<>'information_schema' AND has_schema_privilege(n.oid,'USAGE')
            GROUP BY n.nspname ORDER BY count(c.oid) DESC, n.nspname LIMIT 200
            """, db);
        var schemas = new List<SchemaChoice>();
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) schemas.Add(new(reader.GetString(0), reader.GetInt32(1)));
        return (db.PostgreSqlVersion.ToString(), schemas);
    }
    // Creates a workspace bound to the database after a successful connection; the creator owns it.
    public async Task<object> Create(string userId, DatabaseInput input, CancellationToken ct)
    {
        var (_, schemas) = await Probe(input, ct);
        var schema = input.Schema ?? (schemas.Any(s => s.Name == "public") ? "public" : schemas.FirstOrDefault()?.Name) ?? throw new ArgumentException("invalid_schema");
        if (!schemas.Any(s => s.Name == schema)) throw new ArgumentException("invalid_schema");
        var name = input.Name.Trim();
        var workspace = new Workspace { OwnerId = userId, Name = name, Members = [new Member { UserId = userId }] };
        var registration = new TargetRegistration { WorkspaceId = workspace.Id, Name = name, Host = input.Host, Port = input.Port, Database = input.Database, Schema = schema, SslMode = input.SslMode ?? "Prefer", EncryptedLogin = "" };
        registration.EncryptedLogin = Seal(registration.Id, input.Username, input.Password);
        store.Add(workspace); store.Add(registration);
        await store.SaveChangesAsync(ct);
        return new { workspace.Id, workspace.Name, database = Describe(registration) };
    }
    // Npgsql reads the server's type catalog (pg_type, pg_proc…) when it connects. Some shared read-only servers deny that
    // (for example "permission denied for table pg_proc"); those are then used with PostgreSQL's built-in types only,
    // and other types are read as text. The choice is remembered per server, database and login for the process lifetime.
    private static readonly ConcurrentDictionary<string, bool> BuiltInTypesOnly = new();
    public static async Task<NpgsqlConnection> Open(string connectionString, CancellationToken ct)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var key = builder.Host + ":" + builder.Port + "/" + builder.Database + "/" + builder.Username;
        if (BuiltInTypesOnly.ContainsKey(key)) builder.ServerCompatibilityMode = ServerCompatibilityMode.NoTypeLoading;
        var db = new NpgsqlConnection(builder.ConnectionString);
        try { await db.OpenAsync(ct); return db; }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InsufficientPrivilege && builder.ServerCompatibilityMode != ServerCompatibilityMode.NoTypeLoading)
        {
            await db.DisposeAsync();
            BuiltInTypesOnly[key] = true;
            builder.ServerCompatibilityMode = ServerCompatibilityMode.NoTypeLoading;
            db = new NpgsqlConnection(builder.ConnectionString);
            try { await db.OpenAsync(ct); return db; }
            catch { await db.DisposeAsync(); throw; }
        }
        catch { await db.DisposeAsync(); throw; }
    }
    public static object Describe(TargetRegistration t) => new { t.Name, t.Host, t.Port, t.Database, t.Schema };
    public Task<TargetRegistration?> Find(Guid workspaceId, CancellationToken ct) => store.Set<TargetRegistration>().AsNoTracking().SingleOrDefaultAsync(t => t.WorkspaceId == workspaceId, ct);
    public async Task<string> ConnectionString(TargetRegistration registration, CancellationToken ct)
    {
        if (!Enabled) throw new ArgumentException("user_databases_disabled");
        await CheckDestination(registration.Host, registration.Port, registration.Database, ct);
        var login = Unseal(registration);
        return Build(registration.Host, registration.Port, registration.Database, login[0], login[1], registration.SslMode);
    }
    // Routes under /workspaces/{workspaceId} carry the workspace (membership is checked by the route filter); MCP grants carry it as a claim.
    public static Guid? CurrentWorkspace(HttpContext? http)
    {
        if (http == null) return null;
        if (http.Request.RouteValues.TryGetValue("workspaceId", out var route) && Guid.TryParse(route?.ToString(), out var id)) return id;
        return Guid.TryParse(http.User.FindFirstValue("workspace"), out var claim) ? claim : null;
    }
}
