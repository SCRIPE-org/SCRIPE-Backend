using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Infrastructure.Persistence;

/// <summary>
/// Integrations module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class IntegrationsDbContext : BaseDbContext
{
    protected IntegrationsDbContext(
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
    public DbSet<Integration> Integrations => Set<Integration>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<Core.Domain.Entities.WebhookSubscription> WebhookSubscriptions => Set<Core.Domain.Entities.WebhookSubscription>();
    public DbSet<Core.Domain.Entities.WebhookDeliveryLog> WebhookDeliveryLogs => Set<Core.Domain.Entities.WebhookDeliveryLog>();
    public DbSet<ApiKeyUsageLog> ApiKeyUsageLogs => Set<ApiKeyUsageLog>();
    public DbSet<ApiKeyDailyStats> ApiKeyDailyStats => Set<ApiKeyDailyStats>();
    public DbSet<ApiKeyScopeChangeLog> ApiKeyScopeChangeLogs => Set<ApiKeyScopeChangeLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntegrationsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}