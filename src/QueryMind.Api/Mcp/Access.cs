using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QueryMind.Data;
namespace QueryMind.Mcp;

public sealed class McpGrant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public required string UserId { get; set; }
    public required string Digest { get; set; }
    public DateTime Expires { get; set; }
    public bool AllowQuery { get; set; }
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
public sealed class McpAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, Store store) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var auth = Request.Headers.Authorization.ToString();
        if (!auth.StartsWith("Bearer qm_", StringComparison.Ordinal) || auth.Length != 74) return AuthenticateResult.NoResult();
        var hash = McpGrant.Hash(auth[7..]);
        var grant = await store.Set<McpGrant>().FirstOrDefaultAsync(g => g.Digest == hash && g.Expires > DateTime.UtcNow && store.Members.Any(m => m.WorkspaceId == g.WorkspaceId && m.UserId == g.UserId), Context.RequestAborted);
        if (grant == null || !await store.Users.AnyAsync(u => u.Id == grant.UserId && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow), Context.RequestAborted)) return AuthenticateResult.Fail("expired_or_revoked");
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, grant.UserId), new("workspace", grant.WorkspaceId.ToString()), new("query", grant.AllowQuery.ToString()) };
        return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }
}
public sealed class ToolAccess(IHttpContextAccessor context, Store store)
{
    public Guid Workspace => Guid.Parse(context.HttpContext!.User.FindFirstValue("workspace")!);
    public bool CanExecute => context.HttpContext!.User.HasClaim("query", bool.TrueString);
    public async Task Audit(string name, CancellationToken ct)
    {
        store.Add(new Asset { WorkspaceId = Workspace, Kind = "tool-audit", Title = name, Body = "MCP invocation" });
        await store.SaveChangesAsync(ct);
    }
}
public sealed record GrantInput(bool AllowQuery);
public static class McpAccessRoutes
{
    public static void MapGrants(this RouteGroupBuilder routes)
    {
        routes.MapPost("/mcp/grants", async (Guid workspaceId, GrantInput input, ClaimsPrincipal user, Store db, CancellationToken ct) =>
        {
            var token = "qm_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var grant = new McpGrant { WorkspaceId = workspaceId, UserId = user.FindFirstValue(ClaimTypes.NameIdentifier)!, Digest = McpGrant.Hash(token), Expires = DateTime.UtcNow.AddHours(1), AllowQuery = input.AllowQuery };
            db.Add(grant); await db.SaveChangesAsync(ct); return new { grant.Id, token, grant.Expires };
        });
        routes.MapDelete("/mcp/grants/{id:guid}", async (Guid workspaceId, Guid id, ClaimsPrincipal user, Store db, CancellationToken ct) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var count = await db.Set<McpGrant>().Where(g => g.Id == id && g.WorkspaceId == workspaceId && g.UserId == uid).ExecuteDeleteAsync(ct);
            return count == 1 ? Results.NoContent() : Results.NotFound();
        });
    }
}
