using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QueryMind.Commerce;
using QueryMind.Data;
namespace QueryMind.Intelligence;

// What the assistant receives before it starts: ranked tables, stored values the question names, similar solved questions and definitions.
public sealed record RetrievedContext(List<Citation> Tables, List<string> Domains, List<string> Values, List<Citation> Examples, List<Citation> Definitions, bool Semantic)
{
    public int Count => Tables.Count + Domains.Count + Values.Count + Examples.Count + Definitions.Count;
    public string Render()
    {
        var text = new System.Text.StringBuilder("Retrieved context for this question (from this workspace; use it before calling schema tools, and call them only for what it lacks).\n");
        if (Tables.Count > 0) text.Append("Tables, most relevant first (column (type → referenced table.column)):\n").AppendJoin('\n', Tables.Select(t => "- " + t.Body)).Append('\n');
        if (Domains.Count > 0) text.Append("Every stored value of small text columns (translate the user's words to these literals):\n").AppendJoin('\n', Domains.Select(d => "- " + d)).Append('\n');
        if (Values.Count > 0) text.Append("Stored values matching words in the question; use these exact literals:\n").AppendJoin('\n', Values.Select(v => "- " + v)).Append('\n');
        if (Examples.Count > 0) text.Append("Similar questions whose SQL the user ran before; adapt them when they fit:\n").AppendJoin('\n', Examples.Select(e => "- Q: " + e.Title + "\n  SQL: " + e.Body)).Append('\n');
        if (Definitions.Count > 0) text.Append("Business definitions:\n").AppendJoin('\n', Definitions.Select(d => "- " + d.Body)).Append('\n');
        return text.ToString();
    }
}
public sealed record Hit(Guid Id, string Kind, string Title, string Body, double Distance);

public sealed class SemanticSearch(Store store, Knowledge knowledge, IConfiguration config, IHttpClientFactory factory, Quota quota, CommerceDb commerce, ILogger<SemanticSearch> log)
{
    private const int Dimensions = 768, TableBudget = 6000;
    // Examples are matched by their question; everything else by its text.
    private static string EmbeddingText(Asset a) => a.Kind is "sql-example" or "query" or "report" ? a.Title : a.Body;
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
    // One request embeds a whole batch, which keeps indexing within the per-minute request budget.
    private async Task<List<string>> Embed(Guid workspace, string user, IReadOnlyList<string> inputs, ApprovedModel provider, CancellationToken ct)
    {
        var usage = await quota.Reserve(workspace, user, provider, ct, Quota.EstimateTokens(inputs.Sum(i => i.Length)));
        using var request = new HttpRequestMessage(HttpMethod.Post, provider.Endpoint);
        request.Headers.Authorization = new("Bearer", provider.Key);
        request.Content = JsonContent.Create(new { model = provider.Model, input = inputs, dimensions = Dimensions, encoding_format = "float" });
        using var client = factory.CreateClient("embeddings");
        client.Timeout = TimeSpan.FromSeconds(20);
        using var result = await client.SendAsync(request, ct);
        result.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
        var data = json.RootElement.GetProperty("data").EnumerateArray().Select((e, i) => (Index: e.TryGetProperty("index", out var x) ? x.GetInt32() : i, Vector: e.GetProperty("embedding").Deserialize<float[]>())).OrderBy(e => e.Index).ToList();
        if (data.Count != inputs.Count || data.Any(e => e.Vector?.Length != Dimensions || e.Vector.Any(x => !float.IsFinite(x)))) throw new InvalidDataException("embedding_dimension");
        if (json.RootElement.TryGetProperty("usage", out var counts) && counts.TryGetProperty("total_tokens", out var tokens))
        {
            usage.Tokens = tokens.GetInt64(); await store.SaveChangesAsync(ct);
        }
        return data.Select(e => JsonSerializer.Serialize(e.Vector)).ToList();
    }
    public async Task<IResult> Index(Guid workspace, string user, CancellationToken ct)
    {
        var provider = Approved();
        if (provider == null) return Results.Json(new { code = "free_ai_unavailable" }, statusCode: 503);
        return Results.Ok(new { indexed = await EnsureIndexed(workspace, user, provider, ct), provider.Model });
    }
    // Embeds what is missing for the current model: schema descriptions, application-authored definitions and the questions of saved or
    // executed SQL. User-imported documents and database rows are never sent to the embedding provider.
    private async Task<int> EnsureIndexed(Guid workspace, string user, ApprovedModel provider, CancellationToken ct)
    {
        var permitted = Knowledge.Glossary.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
        var embedded = (await store.Database.SqlQuery<Guid>($"""SELECT asset_id AS "Value" FROM knowledge_embeddings WHERE workspace_id={workspace} AND model={provider.Model}""").ToListAsync(ct)).ToHashSet();
        var candidates = await store.Assets.Where(x => x.WorkspaceId == workspace && (x.Kind == "schema-knowledge" || x.Kind == "sql-example" || x.Kind == "query" || x.Kind == "report" || x.Kind == "knowledge" && permitted.Contains(x.Body)))
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Take(400).ToListAsync(ct);
        var missing = candidates.Where(x => !embedded.Contains(x.Id) && !string.IsNullOrWhiteSpace(EmbeddingText(x))).Take(96).ToList();
        foreach (var batch in missing.Chunk(32))
        {
            var vectors = await Embed(workspace, user, batch.Select(a => EmbeddingText(a)[..Math.Min(EmbeddingText(a).Length, 4000)]).ToList(), provider, ct);
            for (var i = 0; i < batch.Length; i++)
                await store.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO knowledge_embeddings(workspace_id,model,asset_id,embedding) VALUES ({workspace},{provider.Model},{batch[i].Id},CAST({vectors[i]} AS vector)) ON CONFLICT DO NOTHING""", ct);
        }
        return missing.Count;
    }
    private Task<List<Hit>> Nearest(Guid workspace, string model, string vector, string[] kinds, int take, CancellationToken ct) => store.Database.SqlQuery<Hit>($"""
        SELECT a."Id",a."Kind",a."Title",left(a."Body",1500) AS "Body",(e.embedding <=> CAST({vector} AS vector)) AS "Distance"
        FROM knowledge_embeddings e JOIN "Assets" a ON a."Id"=e.asset_id AND a."WorkspaceId"=e.workspace_id
        WHERE e.workspace_id={workspace} AND e.model={model} AND a."Kind" = ANY({kinds})
        ORDER BY e.embedding <=> CAST({vector} AS vector),a."Id" LIMIT {take}
        """).ToListAsync(ct);
    private Task<List<Hit>> Lexical(Guid workspace, string question, string[] kinds, CancellationToken ct)
    {
        var query = string.Join(" OR ", System.Text.RegularExpressions.Regex.Matches(question, @"[\p{L}\p{N}_]+").Select(m => m.Value).Take(24));
        return store.Database.SqlQuery<Hit>($"""
            SELECT "Id","Kind","Title",left("Body",1500) AS "Body",0::float8 AS "Distance" FROM "Assets"
            WHERE "WorkspaceId"={workspace} AND "Kind" = ANY({kinds})
            AND to_tsvector('simple',"Title" || ' ' || "Body") @@ websearch_to_tsquery('simple',{query})
            ORDER BY ts_rank(to_tsvector('simple',"Title" || ' ' || "Body"),websearch_to_tsquery('simple',{query})) DESC,"Id" LIMIT 20
            """).ToListAsync(ct);
    }
    public async Task<RetrievedContext> Context(Guid workspace, string user, string question, CancellationToken ct)
    {
        string[] kinds = ["schema-knowledge", "knowledge", "sql-example", "query", "report"];
        var lexical = await Lexical(workspace, question, kinds, ct);
        List<Hit> semantic = [];
        var provider = Approved();
        if (provider != null)
        {
            // Retrieval improves answers but must never fail the question; without embeddings it falls back to full-text search.
            try
            {
                await EnsureIndexed(workspace, user, provider, ct);
                var vector = (await Embed(workspace, user, [question], provider, ct))[0];
                semantic = await Nearest(workspace, provider.Model, vector, kinds, 30, ct);
            }
            catch (Exception e) when (e is HttpRequestException or ProviderQuotaException or InvalidDataException or JsonException or KeyNotFoundException ||
                                      e is TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(e, "Semantic retrieval unavailable; using full-text retrieval only");
                semantic = [];
            }
        }
        var maxDistance = config.GetValue("AI_RAG_EXAMPLE_MAX_DISTANCE", 0.15);
        List<Hit> Ranked(Func<Hit, bool> keep) => FuseHits(lexical.Where(keep).ToList(), semantic.Where(keep).ToList());

        // Relevant tables first, then the rest while the budget lasts, so small schemas are always complete.
        var tables = await store.Assets.Where(a => a.WorkspaceId == workspace && a.Kind == "schema-knowledge").OrderBy(a => a.Title).Select(a => new Citation(a.Id, a.Title, a.Body)).ToListAsync(ct);
        var order = Ranked(h => h.Kind == "schema-knowledge").Select(h => h.Id).ToList();
        var chosen = new List<Citation>(); var size = 0;
        foreach (var t in tables.OrderBy(t => order.IndexOf(t.Id) is var i && i >= 0 ? i : int.MaxValue).ThenBy(t => t.Title))
        {
            if (size + t.Body.Length > TableBudget && chosen.Count > 0) continue;
            chosen.Add(t); size += t.Body.Length;
        }
        // Examples must be close in meaning: one shared word such as "show" is not enough, so full-text matches are used only without embeddings.
        static bool IsExample(Hit h) => h.Kind is "sql-example" or "query" or "report";
        var examples = (semantic.Count > 0 ? semantic.Where(h => IsExample(h) && h.Distance <= maxDistance) : lexical.Where(IsExample))
            .DistinctBy(h => h.Body.Trim()).Take(3).Select(h => new Citation(h.Id, h.Title, h.Body)).ToList();
        var glossary = Knowledge.Glossary.Split('\n').Select(l => l.Trim()).ToHashSet();
        var definitions = Ranked(h => h.Kind == "knowledge" && glossary.Contains(h.Body.Trim())).Take(3).Select(h => new Citation(h.Id, h.Title, h.Body)).ToList();
        List<string> values = [], domains = [];
        try
        {
            var categorical = await commerce.CategoricalValues(ct);
            values = ValueHints.Match(question, categorical);
            // Enumeration-like columns (status, method, city…) of the chosen tables, so "iptal edilen" can become 'cancelled'.
            // Only columns with a handful of distinct values are listed, never record-level data; AI_RAG_SHARE_COLUMN_VALUES=false turns this off.
            if (config.GetValue("AI_RAG_SHARE_COLUMN_VALUES", true))
            {
                var limit = Math.Clamp(config.GetValue("AI_RAG_MAX_COLUMN_VALUES", 12), 1, 50);
                var chosenTables = chosen.Select(t => t.Title.Replace("commerce.", "")).ToHashSet();
                domains = categorical.Where(c => chosenTables.Contains(c.Key[..c.Key.IndexOf('.')]) && c.Value.Length <= limit)
                    .OrderBy(c => c.Key).Select(c => c.Key + ": " + string.Join(", ", c.Value.Order().Select(v => "'" + v.Replace("'", "''") + "'"))).ToList();
            }
        }
        catch (Exception e) when (e is Npgsql.NpgsqlException or InvalidOperationException) { log.LogWarning(e, "Stored value lookup failed"); }
        return new(chosen, domains, values, examples, definitions, semantic.Count > 0);
    }
    public async Task<List<Citation>> Retrieve(Guid workspace, string user, string text, CancellationToken ct)
    {
        if (!new QuestionValidator().Validate(new Question(text)).IsValid) throw new ArgumentException("invalid_question");
        var lexical = await knowledge.Find(workspace, text, ct);
        var provider = Approved();
        if (provider == null) return lexical;
        var vector = (await Embed(workspace, user, [text], provider, ct))[0];
        var semantic = (await Nearest(workspace, provider.Model, vector, ["knowledge", "schema-knowledge"], 8, ct)).Select(h => new Citation(h.Id, h.Title, h.Body[..Math.Min(h.Body.Length, 700)])).ToList();
        return Fuse(lexical, semantic);
    }
    public static List<Citation> Fuse(List<Citation> lexical, List<Citation> semantic) =>
        new[] { lexical, semantic }.SelectMany(source => source.Select((doc, i) => (doc, score: 1d / (61 + i))))
        .GroupBy(x => x.doc.Id).OrderByDescending(g => g.Sum(x => x.score)).ThenBy(g => g.Key)
        .Take(5).Select(g => g.First().doc).ToList();
    // Reciprocal rank fusion over both result lists.
    private static List<Hit> FuseHits(List<Hit> lexical, List<Hit> semantic) =>
        new[] { lexical, semantic }.SelectMany(source => source.Select((doc, i) => (doc, score: 1d / (61 + i))))
        .GroupBy(x => x.doc.Id).OrderByDescending(g => g.Sum(x => x.score)).ThenBy(g => g.Key)
        .Select(g => g.First().doc).ToList();
}
