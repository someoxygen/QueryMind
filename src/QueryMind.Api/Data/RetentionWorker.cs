using Microsoft.EntityFrameworkCore;
namespace QueryMind.Data;
// Free instances can sleep. Retention resumes with the next running instance.
public sealed class RetentionWorker(IServiceScopeFactory scopes, ILogger<RetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<Store>();
                await db.Set<QueryMind.Mcp.McpGrant>().Where(g => g.Expires < DateTime.UtcNow.AddDays(-1)).ExecuteDeleteAsync(stoppingToken);
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning("Expired MCP grant cleanup deferred."); }
        }
    }
}
