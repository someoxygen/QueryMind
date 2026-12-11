using System.Text;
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
        var schema = await commerce.Schema(ct);
        await using var tx = await store.Database.BeginTransactionAsync(ct);
        await store.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({workspaceId.ToString()},1))", ct);
        var old = await store.Assets.Where(x => x.WorkspaceId == workspaceId && x.Kind == "schema-knowledge").ToListAsync(ct);
        var names = new HashSet<string>();
        foreach (var table in schema.GroupBy(c => c.Table))
        {
            var title = "commerce." + table.Key;
            var body = title + " — " + string.Join(", ", table.Select(c => c.Name + " (" + c.Type + ")"));
            names.Add(title);
            var existing = old.Find(x => x.Title == title);
            if (existing?.Body == body) continue;
            if (existing != null) store.Remove(existing);
            store.Add(new Asset { WorkspaceId = workspaceId, Kind = "schema-knowledge", Title = title, Body = body });
        }
        store.RemoveRange(old.Where(x => !names.Contains(x.Title)));
        await store.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.Ok(new { tables = names.Count, columns = schema.Count });
    }
}
