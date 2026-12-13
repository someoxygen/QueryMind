using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
namespace QueryMind.Intelligence;

// Question → SQL memory. A pair is kept only after the user ran the SQL the assistant proposed for that question,
// so the examples shown to the model are ones a person accepted, not every model output.
public static class Examples
{
    private static string Normalize(string sql) => sql.Trim().TrimEnd(';').Trim();
    public static async Task Remember(Store store, Guid workspace, string user, string sql, CancellationToken ct)
    {
        var target = Normalize(sql);
        if (target.Length == 0) return;
        var since = DateTime.UtcNow.AddDays(-7);
        var turns = await store.Set<ConversationTurn>().Where(t => t.WorkspaceId == workspace && t.UserId == user && t.Sql != null && t.At >= since)
            .OrderByDescending(t => t.Id).Take(50).ToListAsync(ct);
        var turn = turns.FirstOrDefault(t => Normalize(t.Sql!) == target);
        if (turn == null) return;
        var question = turn.Question.Trim();
        if (await store.Assets.AnyAsync(a => a.WorkspaceId == workspace && a.Kind == "sql-example" && a.Title == question && a.Body == target, ct)) return;
        store.Add(new Asset { WorkspaceId = workspace, Kind = "sql-example", Title = question, Body = target });
        await store.SaveChangesAsync(ct);
    }
}
