using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using WorkManagement.Domain.Entities;

namespace WorkManagement.Infrastructure.Persistence;

/// <summary>
/// /// WorkManagement module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class WorkManagementDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public WorkManagementDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "WorkManagement";

    /// <summary>
    /// Dedicated schema for the WorkManagement module (default: "workmanagement").
    /// </summary>
    protected override string? Schema => base.Schema ?? "workmanagement";

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WorkManagementDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
