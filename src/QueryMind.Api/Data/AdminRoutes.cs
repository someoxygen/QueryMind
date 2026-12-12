using Microsoft.EntityFrameworkCore;
using QueryMind.Intelligence;
namespace QueryMind.Data;

public static class AdminRoutes
{
    public static void MapAdministration(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin").RequireAuthorization("Administrator");
        admin.MapPost("/providers/{id}", async (string id, EnabledInput input, Store db, FreeRegistry registry, CancellationToken ct) =>
        {
            if (id is not ("GEMINI" or "GROQ") || input.Enabled && !registry.ChatModels().Any(m => m.Provider == id)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "ProviderSwitches" ("Id","Enabled") VALUES ({id},{input.Enabled}) ON CONFLICT ("Id") DO UPDATE SET "Enabled"=EXCLUDED."Enabled" """, ct);
            return Results.NoContent();
        });
        admin.MapPost("/users/{id}/lock", async (string id, EnabledInput input, System.Security.Claims.ClaimsPrincipal caller, Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser> users) =>
        {
            if (id == users.GetUserId(caller)) return Results.BadRequest();
            var user = await users.FindByIdAsync(id);
            if (user == null) return Results.NotFound();
            var changed = await users.SetLockoutEndDateAsync(user, input.Enabled ? DateTimeOffset.UtcNow.AddYears(1) : null);
            return changed.Succeeded ? Results.NoContent() : Results.BadRequest();
        });
        admin.MapGet("/summary", async (Store db, FreeRegistry models, CancellationToken ct) => new
        {
            users = await db.Users.CountAsync(ct),
            workspaces = await db.Workspaces.CountAsync(ct),
            requests = await db.Usage.CountAsync(u => u.At >= DateTime.UtcNow.Date, ct),
            tokens = await db.Usage.Where(u => u.At >= DateTime.UtcNow.Date).SumAsync(u => (long?)u.Tokens, ct) ?? 0,
            models = models.ChatModels().Select(m => new { m.Provider, m.Model }),
            disabled = await db.ProviderSwitches.Where(m => !m.Enabled).Select(m => m.Id).ToListAsync(ct),
            zeroCostMode = true
        });
        admin.MapGet("/users", (Store db, CancellationToken ct) => db.Users.OrderBy(u => u.Id).Take(100).Select(u => new { u.Id, u.Email, u.LockoutEnd }).ToListAsync(ct));
        admin.MapGet("/events", (Store db, CancellationToken ct) => db.Assets.Where(a => a.Kind == "agent-event" || a.Kind == "tool-audit").OrderByDescending(a => a.CreatedAt).Take(100).Select(a => new { a.WorkspaceId, a.Kind, a.Title, a.CreatedAt }).ToListAsync(ct));
    }
}
public sealed record EnabledInput(bool Enabled);
