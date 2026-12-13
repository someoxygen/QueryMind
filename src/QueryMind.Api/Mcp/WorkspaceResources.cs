using ModelContextProtocol.Server;
using QueryMind.Commerce;
using QueryMind.Data;
using QueryMind.Intelligence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace QueryMind.Mcp;

[McpServerResourceType]
public sealed class WorkspaceResources
{
    // "commerce" names the demo database and "current" the workspace's database, whichever it is.
    private static void Check(string connectionId) { if (connectionId is not ("commerce" or "current")) throw new ArgumentException("unknown_connection"); }
    [McpServerResource(UriTemplate = "querymind://connections/{connectionId}/schema")]
    public static async Task<string> Schema(string connectionId, CommerceDb db, CancellationToken ct) { Check(connectionId); return JsonSerializer.Serialize(await db.Schema(ct)); }
    [McpServerResource(UriTemplate = "querymind://connections/{connectionId}/tables")]
    public static async Task<string> Tables(string connectionId, CommerceDb db, CancellationToken ct) { Check(connectionId); return JsonSerializer.Serialize(await WorkspaceTools.Tables(db, ct)); }
    [McpServerResource(UriTemplate = "querymind://connections/{connectionId}/glossary")]
    public static string Glossary(string connectionId) { Check(connectionId); return Knowledge.Glossary; }
    [McpServerResource(UriTemplate = "querymind://connections/{connectionId}/business-rules")]
    public static string Rules(string connectionId) { Check(connectionId); return "Use completed orders only for sales. Apply discounts per line before summing payments. Subtract settled refunds once per order."; }
    [McpServerResource(UriTemplate = "querymind://queries/{queryId}")]
    public static Task<string> Query(Guid queryId, ToolAccess access, Store db, CancellationToken ct) => Read(queryId, "query", access, db, ct);
    [McpServerResource(UriTemplate = "querymind://reports/{reportId}")]
    public static Task<string> Report(Guid reportId, ToolAccess access, Store db, CancellationToken ct) => Read(reportId, "report", access, db, ct);
    private static async Task<string> Read(Guid id, string kind, ToolAccess access, Store db, CancellationToken ct)
    {
        var row = await db.Assets.Where(x => x.Id == id && x.Kind == kind && x.WorkspaceId == access.Workspace).Select(x => new { x.Title, x.Body, x.CreatedAt }).SingleOrDefaultAsync(ct);
        return row == null ? throw new ArgumentException("unknown_resource") : JsonSerializer.Serialize(row);
    }
}
