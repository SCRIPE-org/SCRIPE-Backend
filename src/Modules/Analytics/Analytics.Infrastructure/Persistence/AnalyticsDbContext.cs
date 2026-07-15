using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Analytics.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Analytics.Infrastructure.Persistence;

/// <summary>
    /// /// Analytics module database context.
    /// /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
    /// /// </summary>
public abstract class AnalyticsDbContext : BaseDbContext
{
public AnalyticsDbContext(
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

        public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();
        public DbSet<AnalyticsDailyMetric> AnalyticsDailyMetrics => Set<AnalyticsDailyMetric>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnalyticsDbContext).Assembly);
                ApplyTenantFilters(modelBuilder);
                }
                }