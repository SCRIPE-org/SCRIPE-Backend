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
    protected override bool IncludeOutboxInMigrations => true;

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
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Media";

    /// <summary>
    /// Dedicated schema for the Media module (default: "media").
    /// </summary>
    protected override string? Schema => base.Schema ?? "media";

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
