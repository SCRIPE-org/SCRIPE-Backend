using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using WorkManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace WorkManagement.Infrastructure.Persistence;

/// <summary>
    /// /// WorkManagement module database context.
    /// /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
    /// /// </summary>
public abstract class WorkManagementDbContext : BaseDbContext
{
public WorkManagementDbContext(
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
public DbSet<WorkItem> WorkItems => Set<WorkItem>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(WorkManagementDbContext).Assembly);
                ApplyTenantFilters(modelBuilder);
                }
                }