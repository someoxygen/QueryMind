using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QueryMind.Data;
using QueryMind.Intelligence;
namespace QueryMind.Tests;

public sealed class VectorIntegration
{
    private sealed class RecordedEmbeddings : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls { get; private set; }
        public HttpClient CreateClient(string name) => new(this, false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            var payload = await req.Content!.ReadFromJsonAsync<JsonElement>(ct);
            var input = payload.GetProperty("input").GetString()!;
            var vector = new float[768];
            vector[input.StartsWith("Net Revenue", StringComparison.Ordinal) || input == "earnings" ? 0 : 1] = 1;
            Calls++;
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { data = new[] { new { embedding = vector } }, usage = new { total_tokens = 2 } }) };
        }
    }
    [DatabaseFact]
    public async Task ModelScopedVectorAndFullTextRetrievalUseRealPostgres()
    {
        var options = new DbContextOptionsBuilder<Store>().UseNpgsql(Environment.GetEnvironmentVariable("APP_DATABASE_CONNECTION_STRING")).Options;
        await using var store = new Store(options);
        var workspace = new Workspace { Name = "Vector integration" };
        var user = Guid.NewGuid().ToString();
        store.Add(workspace);
        foreach (var line in Knowledge.Glossary.Split('\n')) store.Add(new Asset { WorkspaceId = workspace.Id, Kind = "knowledge", Title = line.Split(':')[0].Trim(), Body = line.Trim() });
        await store.SaveChangesAsync();
        try
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GEMINI_API_KEY"] = "fixture",
                ["GEMINI_EMBEDDING_MODEL"] = "fixture-768",
                ["GEMINI_APPROVED_FREE_EMBEDDING_MODEL"] = "fixture-768",
                ["GEMINI_BILLING_DISABLED"] = "true",
                ["GEMINI_VERIFIED_ON"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                ["AI_MAX_GLOBAL_REQUESTS_PER_DAY"] = "100000",
                ["AI_MAX_USER_REQUESTS_PER_DAY"] = "50"
            }).Build();
            var transport = new RecordedEmbeddings();
            var search = new SemanticSearch(store, new Knowledge(store), config, transport, new Quota(store, config));
            await search.Index(workspace.Id, user, default);
            Assert.Equal(8, transport.Calls);
            await search.Index(workspace.Id, user, default); Assert.Equal(8, transport.Calls);
            var hits = await search.Retrieve(workspace.Id, user, "earnings", default);
            Assert.StartsWith("Net Revenue", hits.First().Title);
            config["GEMINI_EMBEDDING_MODEL"] = "other-model"; config["GEMINI_APPROVED_FREE_EMBEDDING_MODEL"] = "other-model";
            Assert.Empty(await search.Retrieve(workspace.Id, user, "earnings", default));
            Assert.StartsWith("Net Revenue", (await search.Retrieve(workspace.Id, user, "Net gelir", default)).First().Title);
        }
        finally { store.Remove(workspace); await store.SaveChangesAsync(); }
    }
}
