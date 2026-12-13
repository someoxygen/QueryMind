using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace QueryMind.Data;

public sealed class Workspace
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OwnerId { get; set; } = "";
    public required string Name { get; set; }
    public List<Member> Members { get; set; } = [];
}
public sealed class Member
{
    public Guid WorkspaceId { get; set; }
    public required string UserId { get; set; }
}
public sealed class Asset
{
    public Guid? DocumentId { get; set; }
    public int Version { get; set; } = 1;
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
public sealed class Usage
{
    public long Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public required string UserId { get; set; }
    public required string Provider { get; set; }
    public required string Model { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public long Tokens { get; set; }
    public int ReservedTokens { get; set; }
}
public sealed class ProviderSwitch
{
    public required string Id { get; set; }
    public bool Enabled { get; set; }
}
public sealed class Store(DbContextOptions<Store> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Usage> Usage => Set<Usage>();
    public DbSet<ProviderSwitch> ProviderSwitches => Set<ProviderSwitch>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<QueryMind.Intelligence.Approval>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        model.Entity<QueryMind.Intelligence.IndexJob>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        model.Entity<QueryMind.Intelligence.IndexJob>().HasIndex(x => new { x.Status, x.CreatedAt });
        model.Entity<QueryMind.Commerce.TargetRegistration>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        model.Entity<QueryMind.Commerce.TargetRegistration>().HasIndex(x => x.WorkspaceId).IsUnique();
        model.Entity<QueryMind.Intelligence.ConversationTurn>().HasIndex(t => new { t.WorkspaceId, t.UserId, t.ConversationId, t.Id });
        model.Entity<QueryMind.Intelligence.ConversationTurn>().HasOne<Workspace>().WithMany().HasForeignKey(t => t.WorkspaceId);
        model.Entity<QueryMind.Mcp.McpGrant>().HasIndex(g => g.Digest).IsUnique();
        model.Entity<QueryMind.Mcp.McpGrant>().HasOne<Workspace>().WithMany().HasForeignKey(g => g.WorkspaceId);
        model.Entity<Member>().HasKey(m => new { m.WorkspaceId, m.UserId });
        model.Entity<Member>().HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId);
        model.Entity<Workspace>().HasMany(x => x.Members).WithOne().HasForeignKey(x => x.WorkspaceId);
        model.Entity<Asset>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        model.Entity<Asset>().HasIndex(x => new { x.WorkspaceId, x.Kind, x.CreatedAt });
        model.Entity<Usage>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        model.Entity<Usage>().HasIndex(x => x.At);
    }
}
