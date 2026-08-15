using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Media.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence;

/// <summary>
/// Media module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class MediaDbContext : BaseDbContext
{
    protected MediaDbContext(
        DbContextOptions options,
        DbContextOptions<MediaDbContext> genericOptions,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    public MediaDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    /// <summary>
    /// Override schema - null means use provider default (dbo for SQL Server).
    /// Set to a specific value if this module uses a custom schema.
    /// </summary>
    protected override string? Schema => null;

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<Medias> Medias => Set<Medias>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
    public DbSet<MediaFolder> MediaFolders => Set<MediaFolder>();
    public DbSet<MediaAccessGrant> MediaAccessGrants => Set<MediaAccessGrant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MediaDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}