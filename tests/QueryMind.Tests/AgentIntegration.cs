using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QueryMind.Intelligence;

namespace QueryMind.Tests;

public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute() { if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APP_DATABASE_CONNECTION_STRING"))) Skip = "Requires migrated PostgreSQL application and demo databases."; }
}
public sealed class AgentIntegration
{
    private sealed class FixtureFactory : ICloudChatFactory
    {
        public IChatClient Open(ApprovedModel model) => new FixtureClient(model.Provider);
    }
    private sealed class FixtureClient(string provider) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            var question = list.First(m => m.Role == ChatRole.User).Text;
            if (question == "simulate temporary failure" && provider == "GEMINI") throw new HttpRequestException("fixture", null, System.Net.HttpStatusCode.ServiceUnavailable);
            if (question == "simulate authentication failure" && provider == "GEMINI") throw new HttpRequestException("fixture", null, System.Net.HttpStatusCode.Unauthorized);
            if (question == "recover from rejected sql")
            {
                var turn = list.Count(m => m.Role == ChatRole.Assistant);
                ChatMessage step = turn switch
                {
                    0 => new(ChatRole.Assistant, [new FunctionCallContent("v", "validate_sql", new Dictionary<string, object?> { { "sql", "SELECT count(*) FROM orders WHERE ordered_on > now() - interval '1 year'" } })]),
                    1 when list.Last().Contents.OfType<FunctionResultContent>().Single().Result?.ToString()?.Contains("sql_rejected") == true =>
                        new(ChatRole.Assistant, "```json\n{\"answer\":\"Orders\",\"sql\":\"SELECT * FROM orders WHERE id = 1 OR 1 = 1\"}\n```"),
                    2 => new(ChatRole.Assistant, "{\"answer\":\"Orders from the last year\",\"sql\":\"SELECT id FROM orders WHERE id > 0 AND id IS NOT NULL ORDER BY id DESC LIMIT 5\"}"),
                    _ => new(ChatRole.Assistant, "unexpected")
                };
                return Task.FromResult(new ChatResponse(step) { Usage = new UsageDetails { TotalTokenCount = 5 } });
            }
            if (question == "save after approval") return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("save", "save_query", new Dictionary<string, object?> { { "title", "Approved query" }, { "sql", "SELECT id FROM orders LIMIT 1" } })])));
            var toolResults = list.Where(m => m.Role == ChatRole.Tool).ToList();
            ChatMessage reply = toolResults.Count switch
            {
                0 => new(ChatRole.Assistant, [new FunctionCallContent("one", "get_schema")]),
                1 when toolResults[0].Contents.OfType<FunctionResultContent>().Any() => new(ChatRole.Assistant, [new FunctionCallContent("two", "calculate_percentage_change", new Dictionary<string, object?> { { "previous", 100 }, { "current", 120 } })]),
                _ => new(ChatRole.Assistant, "{\"answer\":\"Fixture result\",\"sql\":\"SELECT id FROM orders LIMIT 1\"}")
            };
            return Task.FromResult(new ChatResponse(reply) { Usage = new UsageDetails { TotalTokenCount = 12 } });
        }
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => AsyncEnumerable.Empty<ChatResponseUpdate>();
        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
    private static WebApplicationFactory<Program> App(int limit)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GROQ_API_KEY"] = "unit-fixture",
                ["GROQ_CHAT_MODEL"] = "fixture",
                ["GROQ_APPROVED_FREE_CHAT_MODEL"] = "fixture",
                ["GROQ_TOOLS_VERIFIED"] = "true",
                ["GROQ_BILLING_DISABLED"] = "true",
                ["GROQ_VERIFIED_ON"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                ["GEMINI_API_KEY"] = "unit-fixture",
                ["GEMINI_CHAT_MODEL"] = "fixture",
                ["GEMINI_APPROVED_FREE_CHAT_MODEL"] = "fixture",
                ["GEMINI_TOOLS_VERIFIED"] = "true",
                ["GEMINI_BILLING_DISABLED"] = "true",
                ["GEMINI_VERIFIED_ON"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                ["GEMINI_EMBEDDING_MODEL"] = "",
                ["AI_MAX_USER_REQUESTS_PER_DAY"] = limit.ToString(),
                ["AI_MAX_GLOBAL_REQUESTS_PER_DAY"] = "10000"
            }));
            host.ConfigureServices(s => s.AddSingleton<ICloudChatFactory, FixtureFactory>());
        });
    }
    private static async Task<string> SignIn(HttpClient client)
    {
        var account = new { email = Guid.NewGuid() + "@example.invalid", password = Guid.NewGuid() + "!Aa1" };
        (await client.PostAsJsonAsync("/api/v1/auth/register", account)).EnsureSuccessStatusCode();
        var login = await (await client.PostAsJsonAsync("/api/v1/auth/login", account)).Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
        var workspace = await (await client.PostAsJsonAsync("/api/v1/workspaces/", new { name = "Evaluation" })).Content.ReadFromJsonAsync<JsonElement>();
        return "/api/v1/workspaces/" + workspace.GetProperty("id").GetGuid();
    }
    [DatabaseFact]
    public async Task NativeToolsProduceReviewableSqlAndEnforceDailyBudget()
    {
        await using var factory = App(3); using var client = factory.CreateClient();
        var path = await SignIn(client);
        var response = await client.PostAsJsonAsync(path + "/ask/stream", new { text = "Inspect the schema and calculate change" });
        var events = await response.Content.ReadAsStringAsync();
        Assert.Contains("event: result", events);
        Assert.Contains("calculate_percentage_change", events);
        Assert.Contains("sql_validated", events);
        var usage = await client.GetFromJsonAsync<JsonElement[]>(path + "/usage");
        Assert.Equal(36, usage!.Sum(x => x.GetProperty("tokens").GetInt32()));
        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync(path + "/ask", new { text = "Another question" })).StatusCode);
    }
    [DatabaseFact]
    public async Task TransientFailureCanFallbackButCredentialErrorStops()
    {
        await using var factory = App(20); using var client = factory.CreateClient(); var path = await SignIn(client);
        var ok = await client.PostAsJsonAsync(path + "/ask", new { text = "simulate temporary failure" }); ok.EnsureSuccessStatusCode();
        Assert.Equal("GROQ", (await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("provider").GetString());
        var failed = await client.PostAsJsonAsync(path + "/ask", new { text = "simulate authentication failure" });
        Assert.False(failed.IsSuccessStatusCode);
        var usage = await client.GetFromJsonAsync<JsonElement[]>(path + "/usage");
        Assert.Equal(3, usage!.Count(x => x.GetProperty("provider").GetString() == "GROQ"));
    }
    [DatabaseFact]
    public async Task RejectedSqlIsReturnedToTheModelForCorrection()
    {
        await using var factory = App(20); using var client = factory.CreateClient(); var path = await SignIn(client);
        var response = await client.PostAsJsonAsync(path + "/ask", new { text = "recover from rejected sql" }); response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("GEMINI", body.GetProperty("provider").GetString());
        Assert.Equal("SELECT id FROM orders WHERE id > 0 AND id IS NOT NULL ORDER BY id DESC LIMIT 5", body.GetProperty("sql").GetString());
        Assert.Contains("sql_correction", body.GetProperty("steps").EnumerateArray().Select(x => x.GetString()));
    }
    [DatabaseFact]
    public async Task SaveProposalRequiresConfirmationAndIsIdempotent()
    {
        await using var factory = App(10); using var client = factory.CreateClient(); var path = await SignIn(client);
        var result = await client.PostAsJsonAsync(path + "/ask", new { text = "save after approval" }); result.EnsureSuccessStatusCode();
        var id = (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("approvalId").GetGuid();
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>(path + "/assets/query"))!);
        var replies = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync(path + "/approvals/" + id + "/confirm", new { })));
        Assert.All(replies, r => r.EnsureSuccessStatusCode());
        Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(path + "/assets/query"))!);
    }
}
