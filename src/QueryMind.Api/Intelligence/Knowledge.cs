using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
namespace QueryMind.Intelligence;

public sealed record Citation(Guid Id, string Title, string Body);
public sealed class Knowledge(Store store)
{
    public const string Glossary = """
        Net Revenue / Net gelir: completed payments less settled refunds. commerce.sales.net excludes cancellations.
        Gross Revenue / Brüt gelir: collected payments before refunds, after discounts. commerce.sales.gross.
        Average Order Value / Ortalama sipariş tutarı: net revenue divided by completed order count.
        Return Rate / İade oranı: orders with a settled refund divided by completed orders.
        Active Customer / Aktif müşteri: customer with a completed order in the selected period.
        Low Stock Product / Düşük stok: product with fewer than ten units in stock.
        Completed Order / Tamamlanan sipariş: orders.status equals completed.
        Repeat Customer / Tekrar müşteri: customer with at least two completed orders.
        """;
    public async Task<List<Citation>> Find(Guid workspace, string question, CancellationToken ct)
    {
        var terms = System.Text.RegularExpressions.Regex.Matches(question, @"[\p{L}\p{N}_]+").Select(m => m.Value).Take(24);
        var query = string.Join(" OR ", terms);
        return await store.Database.SqlQuery<Citation>($"""
            SELECT "Id","Title",left("Body",700) AS "Body" FROM "Assets"
            WHERE "WorkspaceId"={workspace} AND ("Kind" IN ('chunk','schema-knowledge') OR ("Kind"='knowledge' AND length("Body")<=700))
            AND to_tsvector('simple',"Title" || ' ' || "Body") @@ websearch_to_tsquery('simple',{query})
            ORDER BY ts_rank(to_tsvector('simple',"Title" || ' ' || "Body"),websearch_to_tsquery('simple',{query})) DESC,"Id" LIMIT 5
            """).ToListAsync(ct);
    }
}
