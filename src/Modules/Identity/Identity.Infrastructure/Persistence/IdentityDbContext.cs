using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Identity module database context.
/// Inherits from BaseDbContext for automatic:
/// - Soft delete handling
/// - Audit fields
/// - Database provider conventions (SQL Server/Oracle/PostgreSQL)
/// </summary>
public class IdentityDbContext : BaseDbContext
{
    public IdentityDbContext(DbContextOptions<IdentityDbContext> options, DatabaseOptions databaseOptions) 
        : base(options, databaseOptions)
    {
    }

    // Entities
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure indexes
        ConfigureIndexes(modelBuilder);
    }

    private static void ConfigureIndexes(ModelBuilder modelBuilder)
    {
        // Admin indexes
        modelBuilder.Entity<Admin>()
            .HasIndex(a => a.Username)
            .IsUnique();

        modelBuilder.Entity<Admin>()
            .HasIndex(a => a.Email)
            .IsUnique()
            .HasFilter("Email IS NOT NULL");

        // User indexes
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique()
            .HasFilter("Email IS NOT NULL");

        // Role indexes
        modelBuilder.Entity<Role>()
            .HasIndex(r => r.Code)
            .IsUnique();

        // Permission index
        modelBuilder.Entity<Permission>()
            .HasIndex(p => new { p.Resource, p.Action })
            .IsUnique();

        // Site indexes
        modelBuilder.Entity<Site>()
            .HasIndex(s => s.Code)
            .IsUnique();

        modelBuilder.Entity<Site>()
            .HasIndex(s => s.HierarchyPath);

        // RefreshToken index
        modelBuilder.Entity<RefreshToken>()
            .HasIndex(t => t.Token)
            .IsUnique();

        // OtpCode index
        modelBuilder.Entity<OtpCode>()
            .HasIndex(o => new { o.Email, o.Purpose, o.ExpiresAt });

        // AdminRole composite index
        modelBuilder.Entity<AdminRole>()
            .HasIndex(ar => new { ar.AdminId, ar.RoleId, ar.SiteId })
            .IsUnique();

        // RolePermission composite index
        modelBuilder.Entity<RolePermission>()
            .HasIndex(rp => new { rp.RoleId, rp.PermissionId })
            .IsUnique();
    }
}
