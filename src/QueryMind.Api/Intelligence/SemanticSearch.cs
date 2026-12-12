using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
namespace QueryMind.Intelligence;

public sealed class SemanticSearch(Store store, Knowledge knowledge, IConfiguration config, IHttpClientFactory factory, Quota quota)
{
    public bool Available => Approved() != null;
    private ApprovedModel? Approved()
    {
        var model = config["GEMINI_EMBEDDING_MODEL"];
        var key = config["GEMINI_API_KEY"];
        if (string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(key) || model != config["GEMINI_APPROVED_FREE_EMBEDDING_MODEL"] || config["GEMINI_BILLING_DISABLED"] != "true" ||
           !DateOnly.TryParseExact(config["GEMINI_VERIFIED_ON"], "yyyy-MM-dd", out var date)) return null;
        var age = DateOnly.FromDateTime(DateTime.UtcNow).DayNumber - date.DayNumber;
        return age is >= 0 and <= 30 ? new("GEMINI", model, key, new("https://generativelanguage.googleapis.com/v1beta/openai/embeddings")) : null;
    }
    private async Task<string> Embed(Guid workspace, string user, string input, ApprovedModel provider, CancellationToken ct)
    {
        var usage = await quota.Reserve(workspace, user, provider, ct, input.Length);
        using var request = new HttpRequestMessage(HttpMethod.Post, provider.Endpoint);
        request.Headers.Authorization = new("Bearer", provider.Key);
        request.Content = JsonContent.Create(new { model = provider.Model, input, dimensions = 768, encoding_format = "float" });
        using var client = factory.CreateClient("embeddings");
        client.Timeout = TimeSpan.FromSeconds(20);
        using var result = await client.SendAsync(request, ct);
        result.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
        var vector = json.RootElement.GetProperty("data")[0].GetProperty("embedding").Deserialize<float[]>();
        if (vector?.Length != 768 || vector.Any(x => !float.IsFinite(x))) throw new InvalidDataException("embedding_dimension");
        if (json.RootElement.TryGetProperty("usage", out var counts) && counts.TryGetProperty("total_tokens", out var tokens))
        {
            usage.Tokens = tokens.GetInt64(); await store.SaveChangesAsync(ct);
        }
        return JsonSerializer.Serialize(vector);
    }
    public async Task<IResult> Index(Guid workspace, string user, CancellationToken ct)
    {
        var provider = Approved();
        if (provider == null) return Results.Json(new { code = "free_ai_unavailable" }, statusCode: 503);
        // Only ship definitions authored by the application to the embedding provider.
        var permitted = Knowledge.Glossary.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
        var documents = await store.Assets.Where(x => x.WorkspaceId == workspace && (x.Kind == "schema-knowledge" || x.Kind == "knowledge" && permitted.Contains(x.Body))).OrderBy(x => x.Id).Take(32).ToListAsync(ct);
        var indexed = 0;
        foreach (var d in documents)
        {
            var exists = await store.Database.SqlQuery<int>($"""SELECT 1 AS "Value" FROM knowledge_embeddings WHERE workspace_id={workspace} AND model={provider.Model} AND asset_id={d.Id}""").AnyAsync(ct);
            if (exists) continue;
            var vector = await Embed(workspace, user, d.Body, provider, ct);
            await store.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO knowledge_embeddings(workspace_id,model,asset_id,embedding) VALUES ({workspace},{provider.Model},{d.Id},CAST({vector} AS vector)) ON CONFLICT DO NOTHING""", ct);
            indexed++;
        }
        return Results.Ok(new { indexed, provider.Model });
    }
    public async Task<List<Citation>> Retrieve(Guid workspace, string user, string text, CancellationToken ct)
    {
        if (!new QuestionValidator().Validate(new Question(text)).IsValid) throw new ArgumentException("invalid_question");
        var lexical = await knowledge.Find(workspace, text, ct);
        var provider = Approved();
        if (provider == null) return lexical;
        var vector = await Embed(workspace, user, text, provider, ct);
        var semantic = await store.Database.SqlQuery<Citation>($"""
            SELECT a."Id",a."Title",left(a."Body",700) AS "Body"
            FROM knowledge_embeddings e JOIN "Assets" a ON a."Id"=e.asset_id AND a."WorkspaceId"=e.workspace_id
            WHERE e.workspace_id={workspace} AND e.model={provider.Model} AND a."Kind" IN ('knowledge','schema-knowledge')
            ORDER BY e.embedding <=> CAST({vector} AS vector),a."Id" LIMIT 8
            """).ToListAsync(ct);
        return Fuse(lexical, semantic);
    }
    public static List<Citation> Fuse(List<Citation> lexical, List<Citation> semantic) =>
        new[] { lexical, semantic }.SelectMany(source => source.Select((doc, i) => (doc, score: 1d / (61 + i))))
        .GroupBy(x => x.doc.Id).OrderByDescending(g => g.Sum(x => x.score)).ThenBy(g => g.Key)
        .Take(5).Select(g => g.First().doc).ToList();
}
