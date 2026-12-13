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
public sealed class WriterFactAttribute : FactAttribute
{
    public WriterFactAttribute() { if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DEMO_WRITER_DATABASE_CONNECTION_STRING"))) Skip = "Requires the qm_writer demo connection from scripts/local-db.cjs."; }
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
                    0 => new(ChatRole.Assistant, [new FunctionCallContent("v", "validate_sql", new Dictionary<string, object?> { { "sql", "SELECT missing_column FROM orders" } })]),
                    1 when list.Last().Contents.OfType<FunctionResultContent>().Single().Result?.ToString()?.Contains("database_error") == true =>
                        new(ChatRole.Assistant, "```json\n{\"answer\":\"Orders\",\"sql\":\"SELECT * FROM no_such_table\"}\n```"),
                    2 => new(ChatRole.Assistant, "{\"answer\":\"Orders from the last year\",\"sql\":\"SELECT id FROM orders WHERE id > 0 AND id IS NOT NULL ORDER BY id DESC LIMIT 5\"}"),
                    _ => new(ChatRole.Assistant, "unexpected")
                };
                return Task.FromResult(new ChatResponse(step) { Usage = new UsageDetails { TotalTokenCount = 5 } });
            }
            if (question == "change data through the agent")
                return Task.FromResult(list.Any(m => m.Role == ChatRole.Tool)
                    ? new ChatResponse(new ChatMessage(ChatRole.Assistant, "unexpected"))
                    : new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("w", "execute_sql", new Dictionary<string, object?> { { "sql", "UPDATE orders SET status = status WHERE id = 1" } })])));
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
    [DatabaseFact]
    public async Task SqlTheUserRanBecomesARetrievableExample()
    {
        await using var factory = App(10); using var client = factory.CreateClient(); var path = await SignIn(client);
        var asked = await (await client.PostAsJsonAsync(path + "/ask", new { text = "Inspect the schema and calculate change" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>(path + "/assets/sql-example"))!);
        (await client.PostAsJsonAsync(path + "/query", new { sql = asked.GetProperty("sql").GetString() + ";" })).EnsureSuccessStatusCode();
        var example = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(path + "/assets/sql-example"))!);
        Assert.Equal("Inspect the schema and calculate change", example.GetProperty("title").GetString());
        Assert.Equal("SELECT id FROM orders LIMIT 1", example.GetProperty("body").GetString());
        Assert.NotEmpty((await client.GetFromJsonAsync<JsonElement[]>(path + "/assets/schema-knowledge"))!);
    }
    [DatabaseFact]
    public async Task AnyReadRunsDirectlyAndDatabaseErrorsAreReported()
    {
        await using var factory = App(10); using var client = factory.CreateClient(); var path = await SignIn(client);
        var read = await client.PostAsJsonAsync(path + "/query", new { sql = "WITH c AS (SELECT DISTINCT customer_id FROM orders) SELECT count(*) AS customers, (SELECT max(id) FROM orders) AS last_order FROM c" });
        read.EnsureSuccessStatusCode();
        Assert.Equal(["customers", "last_order"], (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("columns").EnumerateArray().Select(x => x.GetString()));
        var broken = await client.PostAsJsonAsync(path + "/query", new { sql = "SELECT missing_column FROM orders" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal("database_error", (await broken.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
    [WriterFact]
    public async Task WritesRunOnlyAfterTheUserConfirms()
    {
        await using var factory = App(10); using var client = factory.CreateClient(); var path = await SignIn(client);
        var table = "qm_probe_" + Guid.NewGuid().ToString("N")[..12];
        async Task<JsonElement> Pending(string sql)
        {
            var response = await client.PostAsJsonAsync(path + "/query", new { sql });
            Assert.True(response.StatusCode == System.Net.HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("write_approval_required", body.GetProperty("code").GetString());
            return body;
        }
        Task<HttpResponseMessage> Confirm(JsonElement pending) => client.PostAsJsonAsync(path + "/approvals/" + pending.GetProperty("approvalId").GetGuid() + "/confirm", new { });
        Task<HttpResponseMessage> Read() => client.PostAsJsonAsync(path + "/query", new { sql = "SELECT count(*) AS n FROM " + table });

        var create = await Pending("CREATE TABLE " + table + " (id int); INSERT INTO " + table + " VALUES (1), (2)");
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await Read()).StatusCode); // nothing ran before confirmation
        (await Confirm(create)).EnsureSuccessStatusCode();
        var rows = await (await Read()).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, rows.GetProperty("rows")[0][0].GetInt32());

        var declined = await Pending("DELETE FROM " + table);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await client.PostAsJsonAsync(path + "/approvals/" + declined.GetProperty("approvalId").GetGuid() + "/cancel", new { })).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await Confirm(declined)).StatusCode);
        Assert.Equal(2, (await (await Read()).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows")[0][0].GetInt32());

        // Ending the read-only transaction from inside the SQL does not let qm_reader write.
        await Pending("COMMIT; DELETE FROM " + table);
        Assert.Equal(2, (await (await Read()).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows")[0][0].GetInt32());

        var agent = await (await client.PostAsJsonAsync(path + "/ask", new { text = "change data through the agent" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("write", agent.GetProperty("approvalOperation").GetString());
        var updated = await (await client.PostAsJsonAsync(path + "/approvals/" + agent.GetProperty("approvalId").GetGuid() + "/confirm", new { })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, updated.GetProperty("affectedRows").GetInt32());

        (await Confirm(await Pending("DROP TABLE " + table))).EnsureSuccessStatusCode();
    }
}
