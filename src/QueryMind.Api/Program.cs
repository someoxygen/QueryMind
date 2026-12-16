using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QueryMind.Commerce;
using QueryMind.Data;
using QueryMind.Intelligence;
using QueryMind.Mcp;
using ModelContextProtocol.Client;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using Serilog;
using Polly;

if (args.Contains("--utility"))
{
    var host = Host.CreateApplicationBuilder();
    host.Logging.ClearProviders();
    host.Services.AddMcpServer().WithStdioServerTransport().WithTools<AnalyticsTools>().WithPrompts<Prompts>().WithResources<Resources>();
    await host.Build().RunAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
builder.Services.AddSerilog(log => log.MinimumLevel.Warning().MinimumLevel.Override("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", Serilog.Events.LogEventLevel.Fatal).WriteTo.Console());
builder.Services.AddOpenTelemetry().WithTracing(t => t.AddAspNetCoreInstrumentation().AddSource(Diagnostics.Name)).WithMetrics(m => m.AddMeter(Diagnostics.Name));
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 65536);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<Store>(options => options.UseNpgsql(config["APP_DATABASE_CONNECTION_STRING"]));
builder.Services.AddIdentityApiEndpoints<IdentityUser>().AddEntityFrameworkStores<Store>();
builder.Services.AddAuthorization();
builder.Services.AddAuthorizationBuilder().AddPolicy("Administrator", p => p.AddAuthenticationSchemes(IdentityConstants.BearerScheme).RequireAuthenticatedUser().RequireAssertion(c =>
    !string.IsNullOrWhiteSpace(config["ADMIN_USER_ID"]) && c.User.FindFirstValue(ClaimTypes.NameIdentifier) == config["ADMIN_USER_ID"]));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ToolAccess>();
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, McpAuthentication>("ScopedMcp", null);
builder.Services.AddAuthorizationBuilder().AddPolicy("Mcp", p => p.AddAuthenticationSchemes("ScopedMcp").RequireAuthenticatedUser());
builder.Services.AddScoped<CommerceDb>();
builder.Services.AddScoped<UserDatabases>();
builder.Services.AddScoped<Knowledge>();
builder.Services.AddHostedService<RetentionWorker>();
builder.Services.AddSingleton<IndexSignal>();
builder.Services.AddHostedService<IndexWorker>();
builder.Services.AddSingleton<ICloudChatFactory, CloudChatFactory>();
builder.Services.AddHttpClient("cloud-chat").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<Assistant>(); builder.Services.AddScoped<Quota>(); builder.Services.AddScoped<SemanticSearch>();
builder.Services.AddHttpClient("embeddings").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .AddResilienceHandler("embedding-timeout", pipeline => pipeline.AddTimeout(TimeSpan.FromSeconds(20)));
builder.Services.AddSingleton<FreeRegistry>();
builder.Services.AddSingleton<UtilityClient>();
builder.Services.AddMcpServer().WithHttpTransport(o => o.Stateless = true).WithTools<AnalyticsTools>().WithTools<DataTools>().WithTools<WorkspaceTools>().WithPrompts<Prompts>().WithResources<Resources>()
    .WithResources<WorkspaceResources>().WithRequestFilters(f => f.AddCallToolFilter(next => async (context, ct) =>
    {
        var access = context.Services!.GetRequiredService<ToolAccess>();
        await access.Audit(context.Params?.Name ?? "unknown", ct);
        return await next(context, ct);
    }));
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<AnswerCache>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(config["FRONTEND_ORIGIN"] ?? "http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddRateLimiter(o =>
{
    o.AddPolicy("query", ctx => RateLimitPartition.GetConcurrencyLimiter(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous", _ => new() { PermitLimit = 2, QueueLimit = 0 }));
    o.RejectionStatusCode = 429;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = 90, Window = TimeSpan.FromMinutes(1) }));
});
var app = builder.Build();
app.UseExceptionHandler(error => error.Run(async ctx =>
{
    var ex = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    ctx.Response.StatusCode = ex switch { QuotaException => 429, ArgumentException or Npgsql.PostgresException => 400, WriteApprovalRequiredException => 409, Npgsql.NpgsqlException => 502, _ => 503 };
    // SQL is user-written, so PostgreSQL's own message is the useful answer; internal codes are short snake_case words.
    await ctx.Response.WriteAsJsonAsync(new
    {
        code = ex switch
        {
            QuotaException => "free_quota_exhausted",
            Npgsql.PostgresException => "database_error",
            WriteApprovalRequiredException => "write_requires_approval",
            Npgsql.NpgsqlException => "database_unreachable",
            ArgumentException a when System.Text.RegularExpressions.Regex.IsMatch(a.Message, "^[a-z_]{3,40}$") => a.Message,
            ArgumentException => "invalid_request",
            _ => "service_unavailable"
        },
        // A connected database reports its own connection problems (refused, timeout, TLS); the messages carry no secrets.
        detail = ex is Npgsql.PostgresException p ? p.MessageText : ex is Npgsql.NpgsqlException n ? (n.InnerException?.Message ?? n.Message) : null
    });
}));
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapOpenApi();
app.MapMcp("/mcp").RequireAuthorization("Mcp");
app.MapGet("/health", () => new { status = "up" });
var api = app.MapGroup("/api/v1");
api.MapAdministration();
api.MapGet("/me", (ClaimsPrincipal u) => new { admin = !string.IsNullOrWhiteSpace(config["ADMIN_USER_ID"]) && u.FindFirstValue(ClaimTypes.NameIdentifier) == config["ADMIN_USER_ID"] }).RequireAuthorization();
api.MapGet("/status", async (FreeRegistry registry, Store db, CancellationToken ct) =>
{
    var disabled = await db.ProviderSwitches.Where(p => !p.Enabled).Select(p => p.Id).ToListAsync(ct);
    return new { zeroCostMode = true, providers = registry.ChatModels().Where(m => !disabled.Contains(m.Provider)).Select(m => new { m.Provider, m.Model }) };
});
api.MapGroup("/auth").MapIdentityApi<IdentityUser>();
api.MapGet("/overview", async (CommerceDb commerce, Microsoft.Extensions.Caching.Memory.IMemoryCache cache, CancellationToken ct) =>
{
    return await Microsoft.Extensions.Caching.Memory.CacheExtensions.GetOrCreateAsync(cache, "synthetic-overview", async entry =>
    {
        entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
        return new { monthly = await commerce.Execute(Gateway.Monthly, ct), totals = await commerce.Execute(Gateway.Totals, ct), cities = await commerce.Execute(Gateway.Cities, ct), recent = await commerce.Execute(Gateway.Recent, ct) };
    });
});
static string UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
var work = api.MapGroup("/workspaces").RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(IdentityConstants.BearerScheme).RequireAuthenticatedUser().Build());
work.AddEndpointFilter(async (ctx, next) =>
{
    var http = ctx.HttpContext;
    var db = http.RequestServices.GetRequiredService<Store>();
    var uid = UserId(http.User);
    return await db.Users.AnyAsync(u => u.Id == uid && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow), http.RequestAborted) ? await next(ctx) : Results.Forbid();
});
work.MapGet("/", async (Store db, ClaimsPrincipal u, CancellationToken ct) =>
{
    var uid = UserId(u);
    var spaces = await db.Workspaces.Where(w => w.Members.Any(m => m.UserId == uid)).Select(w => new { w.Id, w.Name }).ToListAsync(ct);
    var ids = spaces.Select(w => w.Id).ToList();
    var databases = await db.Set<TargetRegistration>().Where(t => ids.Contains(t.WorkspaceId)).ToDictionaryAsync(t => t.WorkspaceId, ct);
    return spaces.Select(w => new { w.Id, w.Name, database = databases.TryGetValue(w.Id, out var t) ? UserDatabases.Describe(t) : null });
});
// Connecting a database creates a workspace for it; workspaces created without one keep using the demo database.
work.MapGet("/databases/status", (UserDatabases databases) => new { enabled = databases.Enabled });
work.MapPost("/databases/probe", async (DatabaseInput input, UserDatabases databases, CancellationToken ct) =>
{
    var (version, schemas) = await databases.Probe(input, ct);
    return new { version, schemas };
}).RequireRateLimiting("query");
work.MapPost("/databases", async (DatabaseInput input, ClaimsPrincipal u, UserDatabases databases, CancellationToken ct) => Results.Ok(await databases.Create(UserId(u), input, ct))).RequireRateLimiting("query");
work.MapPost("/", async (NameInput input, Store db, ClaimsPrincipal u, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 80) return Results.BadRequest();
    var w = new Workspace { OwnerId = UserId(u), Name = input.Name.Trim(), Members = [new Member { UserId = UserId(u) }] };
    db.Add(w);
    foreach (var line in Knowledge.Glossary.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        db.Add(new Asset { WorkspaceId = w.Id, Kind = "knowledge", Title = line.Split(':')[0].Trim(), Body = line.Trim() });
    await db.SaveChangesAsync(ct); return Results.Ok(new { w.Id, w.Name });
});
var scope = work.MapGroup("/{workspaceId:guid}").AddEndpointFilter(async (context, next) =>
{
    var http = context.HttpContext;
    var db = http.RequestServices.GetRequiredService<Store>();
    var id = Guid.Parse(http.Request.RouteValues["workspaceId"]!.ToString()!);
    var uid = UserId(http.User); if (!await db.Members.AnyAsync(m => m.WorkspaceId == id && m.UserId == uid, http.RequestAborted)) return Results.NotFound();
    return await next(context);
});
scope.MapGet("/schema", (CommerceDb db, CancellationToken ct) => db.Schema(ct));
scope.MapPost("/schema/refresh", KnowledgeIngestion.RefreshSchema);
scope.MapGrants();
scope.MapJobs();
scope.MapApprovals();
scope.MapGet("/database", (CommerceDb db, CancellationToken ct) => db.Summary(ct));
scope.MapManagement();
scope.MapGet("/relationships", (CommerceDb db, CancellationToken ct) => db.Relationships(ct));
scope.MapGet("/templates", async (CommerceDb db, CancellationToken ct) => (await db.Source(ct)).Demo ? Gateway.Templates : Array.Empty<string>());
scope.MapPost("/explain", (SqlInput input, CommerceDb db, CancellationToken ct) => db.Explain(input.Sql, ct)).RequireRateLimiting("query");
scope.MapPost("/query", async (Guid workspaceId, SqlInput input, ClaimsPrincipal user, CommerceDb commerce, Store db, CancellationToken ct) =>
{
    Result result;
    try { result = await commerce.Execute(input.Sql, ct); }
    catch (WriteApprovalRequiredException) { return await ApprovalRoutes.RequireWriteApproval(db, workspaceId, user.FindFirstValue(ClaimTypes.NameIdentifier)!, input.Sql, ct); }
    db.Add(new Asset { WorkspaceId = workspaceId, Kind = "history", Title = "SQL query", Body = input.Sql }); await db.SaveChangesAsync(ct);
    await Examples.Remember(db, workspaceId, UserId(user), input.Sql, ct);
    return Results.Ok(result);
}).RequireRateLimiting("query");
scope.MapGet("/assets/{kind}", (Guid workspaceId, string kind, Store db, CancellationToken ct) => db.Assets.Where(x => x.WorkspaceId == workspaceId && x.Kind == kind).OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct));
scope.MapPost("/assets/{kind}", async (Guid workspaceId, string kind, AssetInput input, Store db, CommerceDb commerce, CancellationToken ct) =>
{
    if (kind is not ("report" or "query" or "knowledge") || string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 120 || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 12000) return Results.BadRequest();
    var item = new Asset { WorkspaceId = workspaceId, Kind = kind, Title = input.Title.Trim(), Body = input.Body };
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    if (kind == "knowledge")
    {
        var lockKey = workspaceId + "/" + item.Title;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey},12))", ct);
        var prior = await db.Assets.Where(x => x.WorkspaceId == workspaceId && x.Kind == "knowledge" && x.Title == item.Title).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (prior != null)
        {
            if (prior.Body == input.Body) return Results.Ok(prior);
            prior.Kind = "knowledge-version"; item.Version = prior.Version + 1;
            await db.Assets.Where(x => x.WorkspaceId == workspaceId && x.DocumentId == prior.Id && x.Kind == "chunk").ExecuteUpdateAsync(u => u.SetProperty(x => x.Kind, "chunk-version"), ct);
        }
    }
    db.Add(item);
    if (kind == "knowledge" && input.Body.Length > 700)
    {
        var number = 0;
        foreach (var chunk in KnowledgeIngestion.Chunks(input.Body))
            db.Add(new Asset { WorkspaceId = workspaceId, DocumentId = item.Id, Version = item.Version, Kind = "chunk", Title = $"{input.Title} · {++number}", Body = chunk });
    }
    await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return Results.Ok(item);
});
scope.MapGet("/usage", (Guid workspaceId, Store db, CancellationToken ct) => db.Usage.Where(x => x.WorkspaceId == workspaceId).OrderByDescending(x => x.At).Take(100).Select(x => new { x.At, x.Provider, x.Model, x.Tokens }).ToListAsync(ct));
scope.MapPost("/ask", (Guid workspaceId, Question input, ClaimsPrincipal user, Assistant assistant, CancellationToken ct) => assistant.Ask(workspaceId, UserId(user), input.Text, ct, input.ConversationId));
scope.MapPost("/ask/stream", async (Guid workspaceId, Question input, HttpContext http, Assistant assistant, CancellationToken ct) =>
{
    http.Response.ContentType = "text/event-stream";
    http.Response.Headers.CacheControl = "no-store";
    async Task Emit(string kind, object? data)
    {
        await http.Response.WriteAsync($"event: {kind}\ndata: {System.Text.Json.JsonSerializer.Serialize(data)}\n\n", ct);
        await http.Response.Body.FlushAsync(ct);
    }
    await Emit("state", new { state = "started" });
    try
    {
        var response = await assistant.Ask(workspaceId, UserId(http.User), input.Text, ct, input.ConversationId, e => Emit("state", e));
        var status = (response as IStatusCodeHttpResult)?.StatusCode ?? 200;
        await Emit(status >= 400 ? "error" : "result", (response as IValueHttpResult)?.Value);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    catch (Exception) { await Emit("error", new { code = "service_unavailable" }); }
});
scope.MapPost("/retrieval", (Guid workspaceId, Question input, Knowledge knowledge, CancellationToken ct) => knowledge.Find(workspaceId, input.Text, ct));
scope.MapPost("/retrieval/hybrid", (Guid workspaceId, Question input, ClaimsPrincipal user, SemanticSearch search, CancellationToken ct) => search.Retrieve(workspaceId, UserId(user), input.Text, ct));
scope.MapPost("/retrieval/index", (Guid workspaceId, ClaimsPrincipal user, SemanticSearch search, CancellationToken ct) => search.Index(workspaceId, UserId(user), ct));
scope.MapGet("/mcp/tools", async (UtilityClient utility, CancellationToken ct) => (await (await utility.Connect(ct)).ListToolsAsync(cancellationToken: ct)).Select(t => new { t.Name, t.Description, t.JsonSchema }));
scope.MapPost("/mcp/tools/{name}", async (string name, Dictionary<string, System.Text.Json.JsonElement> args, UtilityClient utility, CancellationToken ct) =>
{
    var client = await utility.Connect(ct);
    if (!(await client.ListToolsAsync(cancellationToken: ct)).Any(t => t.Name == name)) return Results.NotFound();
    return Results.Ok(await client.CallToolAsync(name, args.ToDictionary(p => p.Key, p => (object?)p.Value), cancellationToken: ct));
});
app.Run();
public record Question(string Text, Guid? ConversationId = null);
public record NameInput(string Name);
public record SqlInput(string Sql);
public record AssetInput(string Title, string Body);
public partial class Program;
