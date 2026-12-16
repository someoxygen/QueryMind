using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
namespace QueryMind.Intelligence;

public sealed class IndexJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public required string UserId { get; set; }
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
public static class JobRoutes
{
    public static void MapJobs(this RouteGroupBuilder routes)
    {
        routes.MapPost("/jobs/index", async (Guid workspaceId, ClaimsPrincipal user, Store db, SemanticSearch search, IndexSignal signal, CancellationToken ct) =>
        {
            if (!search.Available) return Results.Json(new { code = "free_ai_unavailable" }, statusCode: 503);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({workspaceId.ToString()},4))", ct);
            var running = await db.Set<IndexJob>().FirstOrDefaultAsync(j => j.WorkspaceId == workspaceId && (j.Status == "pending" || j.Status == "running"), ct);
            if (running != null) return Results.Ok(new { running.Id, running.Status });
            var job = new IndexJob { WorkspaceId = workspaceId, UserId = user.FindFirstValue(ClaimTypes.NameIdentifier)! };
            db.Add(job); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            signal.Notify();
            return Results.Ok(new { job.Id, job.Status });
        });
        routes.MapGet("/jobs", (Guid workspaceId, Store db, CancellationToken ct) => db.Set<IndexJob>().Where(j => j.WorkspaceId == workspaceId).OrderByDescending(j => j.CreatedAt).Take(20).Select(j => new { j.Id, j.Status, j.CreatedAt, j.CompletedAt }).ToListAsync(ct));
    }
}
// Wakes the worker when a job is queued, so an idle API sends no queries and a scale-to-zero database (Neon Free) can suspend.
public sealed class IndexSignal
{
    private readonly SemaphoreSlim pending = new(0, 1);
    public void Notify() { try { pending.Release(); } catch (SemaphoreFullException) { } }
    public Task<bool> Wait(TimeSpan timeout, CancellationToken ct) => pending.WaitAsync(timeout, ct);
}
public sealed class IndexWorker(IServiceScopeFactory scopes, IConfiguration settings, IndexSignal signal, ILogger<IndexWorker> logger) : BackgroundService
{
    // Without a signal the queue is still checked at startup and at this interval, which covers jobs queued by another instance.
    private static readonly TimeSpan IdleCheck = TimeSpan.FromHours(6);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(1);
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(settings["APP_DATABASE_CONNECTION_STRING"])) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = IdleCheck;
            try { while (await ProcessOne(stoppingToken)) { } }
            catch (Exception) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning("Index job polling deferred."); wait = RetryAfterFailure; }
            try { await signal.Wait(wait, stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }
    private async Task<bool> ProcessOne(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Store>();
        var jobs = db.Set<IndexJob>();
        await jobs.Where(j => j.Status == "running" && j.StartedAt < DateTime.UtcNow.AddMinutes(-15)).ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, "interrupted").SetProperty(j => j.CompletedAt, DateTime.UtcNow), ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await jobs.FromSqlRaw("""SELECT * FROM "IndexJob" WHERE "Status"='pending' ORDER BY "CreatedAt" LIMIT 1 FOR UPDATE SKIP LOCKED""").AsAsyncEnumerable().FirstOrDefaultAsync(ct);
        if (job == null) return false;
        job.Status = "running"; job.StartedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(10));
            if (!await db.Members.AnyAsync(m => m.WorkspaceId == job.WorkspaceId && m.UserId == job.UserId, ct)) job.Status = "denied";
            else
            {
                var result = await scope.ServiceProvider.GetRequiredService<SemanticSearch>().Index(job.WorkspaceId, job.UserId, timeout.Token);
                job.Status = (result as IStatusCodeHttpResult)?.StatusCode >= 400 ? "unavailable" : "succeeded";
            }
        }
        catch (QuotaException) { job.Status = "quota_exhausted"; }
        catch (ProviderQuotaException) { job.Status = "quota_exhausted"; }
        catch (Exception) when (!ct.IsCancellationRequested) { job.Status = "failed"; }
        job.CompletedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct);
        return true;
    }
}
