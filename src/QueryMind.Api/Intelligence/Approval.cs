using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
using QueryMind.Commerce;
namespace QueryMind.Intelligence;

public sealed class Approval
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public required string UserId { get; set; }
    public required string Operation { get; set; }
    public required string Title { get; set; }
    public required string Sql { get; set; }
    public DateTime Expires { get; set; } = DateTime.UtcNow.AddMinutes(10);
    public DateTime? Confirmed { get; set; }
    public string? ResultJson { get; set; }
}
public static class ApprovalRoutes
{
    public static void MapApprovals(this RouteGroupBuilder routes)
    {
        routes.MapPost("/approvals/{id:guid}/confirm", async (Guid workspaceId, Guid id, ClaimsPrincipal user, Store store, CommerceDb db, CancellationToken ct) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
            await using var tx = await store.Database.BeginTransactionAsync(ct);
            await store.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()},8))", ct);
            var approval = await store.Set<Approval>().SingleOrDefaultAsync(a => a.Id == id && a.WorkspaceId == workspaceId && a.UserId == uid, ct);
            if (approval == null || approval.Expires < DateTime.UtcNow) return Results.NotFound();
            if (approval.ResultJson != null) return Results.Content(approval.ResultJson, "application/json");
            Gateway.Compile(approval.Sql, await db.Schema(ct));
            object result;
            if (approval.Operation == "execute")
            {
                result = await db.Execute(approval.Sql, ct);
                store.Add(new Asset { WorkspaceId = workspaceId, Kind = "history", Title = approval.Title, Body = approval.Sql });
            }
            else if (approval.Operation is "query" or "report")
            {
                var item = new Asset { WorkspaceId = workspaceId, Kind = approval.Operation, Title = approval.Title, Body = approval.Sql };
                store.Add(item); result = new { item.Id, item.Title };
            }
            else return Results.BadRequest();
            approval.Confirmed = DateTime.UtcNow;
            approval.ResultJson = JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            await store.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return Results.Content(approval.ResultJson, "application/json");
        }).RequireRateLimiting("query");
    }
}
