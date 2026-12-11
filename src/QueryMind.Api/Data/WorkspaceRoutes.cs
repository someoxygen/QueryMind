using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace QueryMind.Data;

public sealed record BoardInput(string Name, Guid[] Reports);
public static class WorkspaceRoutes
{
    public static void MapManagement(this RouteGroupBuilder scope)
    {
        scope.MapGet("/settings", async (Guid workspaceId, ClaimsPrincipal user, Store db, CancellationToken ct) =>
        {
            var owner = await db.Workspaces.Where(w => w.Id == workspaceId).Select(w => w.OwnerId).SingleAsync(ct);
            var members = await (from m in db.Members join u in db.Users on m.UserId equals u.Id where m.WorkspaceId == workspaceId select new { u.Id, u.Email }).ToListAsync(ct);
            return new { owner = owner == user.FindFirstValue(ClaimTypes.NameIdentifier), members };
        });
        scope.MapPost("/rename", async (Guid workspaceId, NameInput input, ClaimsPrincipal user, Store db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 80) return Results.BadRequest();
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
            return await db.Workspaces.Where(w => w.Id == workspaceId && w.OwnerId == uid).ExecuteUpdateAsync(a => a.SetProperty(w => w.Name, input.Name.Trim()), ct) == 1 ? Results.NoContent() : Results.Forbid();
        });
        scope.MapPost("/members", async (Guid workspaceId, EmailInput input, ClaimsPrincipal user, Store db, UserManager<IdentityUser> users, CancellationToken ct) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!await db.Workspaces.AnyAsync(w => w.Id == workspaceId && w.OwnerId == uid, ct)) return Results.Forbid();
            var member = await users.FindByEmailAsync(input.Email);
            if (member == null) return Results.NotFound();
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "Members" ("WorkspaceId","UserId") VALUES ({workspaceId},{member.Id}) ON CONFLICT DO NOTHING""", ct);
            return Results.NoContent();
        });
        scope.MapPost("/boards", async (Guid workspaceId, BoardInput input, Store db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 120 || input.Reports == null || input.Reports.Length is 0 or > 8) return Results.BadRequest();
            var ids = input.Reports.Distinct().ToArray();
            if (await db.Assets.CountAsync(x => x.WorkspaceId == workspaceId && x.Kind == "report" && ids.Contains(x.Id), ct) != ids.Length) return Results.BadRequest();
            var board = new Asset { WorkspaceId = workspaceId, Kind = "dashboard", Title = input.Name.Trim(), Body = JsonSerializer.Serialize(ids) };
            db.Add(board); await db.SaveChangesAsync(ct); return Results.Ok(board);
        });
    }
}
public sealed record EmailInput(string Email);
