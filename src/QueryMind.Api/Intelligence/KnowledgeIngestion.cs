using Microsoft.EntityFrameworkCore;
using QueryMind.Commerce;
using QueryMind.Data;
namespace QueryMind.Intelligence;

public static class KnowledgeIngestion
{
    public static IEnumerable<string> Chunks(string markdown)
    {
        const int max = 700, overlap = 80;
        var text = markdown.Replace("\r\n", "\n").Trim();
        for (var start = 0; start < text.Length;)
        {
            var end = Math.Min(start + max, text.Length);
            if (end < text.Length)
            {
                var boundary = text.LastIndexOfAny(['\n', ' '], end - 1, max / 2);
                if (boundary > start) end = boundary + 1;
            }
            yield return text[start..end].Trim();
            if (end == text.Length) yield break;
            start = end - overlap;
        }
    }
    public static async Task<IResult> RefreshSchema(Guid workspaceId, Store store, CommerceDb commerce, CancellationToken ct)
    {
        var (tables, columns) = await SyncSchema(workspaceId, store, commerce, ct);
        return Results.Ok(new { tables, columns });
    }
    // One description per table with column types and foreign keys in both directions. Unchanged descriptions keep their
    // embeddings; changed ones are replaced, which removes their stale embeddings through the cascade.
    public static async Task<(int Tables, int Columns)> SyncSchema(Guid workspaceId, Store store, CommerceDb commerce, CancellationToken ct)
    {
        var schema = await commerce.Schema(ct);
        var relations = await commerce.Relations(ct);
        var prefix = (await commerce.Source(ct)).Schema + ".";
        await using var tx = await store.Database.BeginTransactionAsync(ct);
        await store.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({workspaceId.ToString()},1))", ct);
        var old = await store.Assets.Where(x => x.WorkspaceId == workspaceId && x.Kind == "schema-knowledge").ToListAsync(ct);
        var names = new HashSet<string>();
        foreach (var table in schema.GroupBy(c => c.Table))
        {
            var title = prefix + table.Key;
            string Column(Column c) => c.Name + " (" + c.Type + (relations.FirstOrDefault(r => r.Table == table.Key && r.Column == c.Name) is { } r ? " → " + r.Target + "." + r.Key : "") + ")";
            var referencedBy = relations.Where(r => r.Target == table.Key).Select(r => r.Table + "." + r.Column).ToArray();
            var body = title + ": " + string.Join(", ", table.Select(Column)) + (referencedBy.Length > 0 ? "; referenced by " + string.Join(", ", referencedBy) : "");
            names.Add(title);
            var existing = old.Find(x => x.Title == title);
            if (existing?.Body == body) continue;
            if (existing != null) store.Remove(existing);
            store.Add(new Asset { WorkspaceId = workspaceId, Kind = "schema-knowledge", Title = title, Body = body });
        }
        store.RemoveRange(old.Where(x => !names.Contains(x.Title)));
        await store.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return (names.Count, schema.Count);
    }
}
