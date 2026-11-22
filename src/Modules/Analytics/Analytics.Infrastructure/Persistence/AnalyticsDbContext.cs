using Analytics.Domain.Entities;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Analytics.Infrastructure.Persistence;

/// <summary>
/// /// Analytics module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class AnalyticsDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public AnalyticsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Analytics";

    /// <summary>
    /// Dedicated schema for the Analytics module (default: "analytics").
    /// </summary>
    protected override string? Schema => base.Schema ?? "analytics";

    public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();
    public DbSet<AnalyticsDailyMetric> AnalyticsDailyMetrics => Set<AnalyticsDailyMetric>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnalyticsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
