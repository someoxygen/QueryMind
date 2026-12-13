using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using QueryMind.Data;
using QueryMind.Commerce;
using QueryMind.Intelligence;
namespace QueryMind.Mcp;

[McpServerToolType]
public sealed class WorkspaceTools
{
    [McpServerTool(Name = "querymind_list_connections")] public static async Task<string[]> Connections(CommerceDb db, CancellationToken ct) => [(await db.Source(ct)).Demo ? "commerce" : "current"];
    [McpServerTool(Name = "querymind_list_tables")] public static async Task<string[]> Tables(CommerceDb db, CancellationToken ct) => (await db.Schema(ct)).Select(c => c.Table).Distinct().ToArray();
    [McpServerTool(Name = "querymind_describe_table")] public static async Task<List<Column>> Describe(string table, CommerceDb db, CancellationToken ct) => (await db.Schema(ct)).Where(c => c.Table == table).ToList();
    [McpServerTool(Name = "querymind_get_relationships")] public static Task<Result> Relationships(CommerceDb db, CancellationToken ct) => db.Relationships(ct);
    [McpServerTool(Name = "querymind_search_knowledge")] public static Task<List<Citation>> Search(string question, ToolAccess access, Knowledge knowledge, CancellationToken ct) => knowledge.Find(access.Workspace, question, ct);
    [McpServerTool(Name = "querymind_get_business_definition")] public static IEnumerable<string> Definition(string term) => Knowledge.Glossary.Split('\n').Where(l => l.Split(':')[0].Contains(term, StringComparison.OrdinalIgnoreCase));
    [McpServerTool(Name = "querymind_explain_sql")] public static Task<Result> Explain(string sql, CommerceDb db, CancellationToken ct) => db.Explain(sql, ct);
    [McpServerTool(Name = "querymind_execute_readonly_query")]
    public static async Task<Result> Execute(string sql, ToolAccess access, CommerceDb db, CancellationToken ct)
    {
        if (!access.CanExecute) throw new UnauthorizedAccessException();
        return await db.Execute(sql, ct);
    }
    [McpServerTool(Name = "querymind_get_saved_queries")] public static Task<List<Asset>> Saved(ToolAccess access, Store store, CancellationToken ct) => store.Assets.Where(x => x.WorkspaceId == access.Workspace && x.Kind == "query").OrderByDescending(x => x.CreatedAt).Take(50).ToListAsync(ct);
    [McpServerTool(Name = "querymind_generate_report")]
    public static async Task<Guid> Report(string title, string sql, ToolAccess access, CommerceDb db, Store store, CancellationToken ct)
    {
        if (!access.CanExecute || title.Length is 0 or > 120) throw new ArgumentException("report_denied");
        var report = new Asset { WorkspaceId = access.Workspace, Kind = "report", Title = title, Body = sql };
        store.Add(report); await store.SaveChangesAsync(ct); return report.Id;
    }
}
