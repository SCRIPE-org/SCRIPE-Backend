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
    protected override bool IncludeOutboxInMigrations => true;

    protected IntegrationsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Integrations";

    /// <summary>
    /// Dedicated schema for the Integrations module (default: "integrations").
    /// </summary>
    protected override string? Schema => base.Schema ?? "integrations";

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<Integration> Integrations => Set<Integration>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<Core.Domain.Entities.WebhookSubscription> WebhookSubscriptions =>
        Set<Core.Domain.Entities.WebhookSubscription>();
    public DbSet<Core.Domain.Entities.WebhookDeliveryLog> WebhookDeliveryLogs =>
        Set<Core.Domain.Entities.WebhookDeliveryLog>();
    public DbSet<ApiKeyUsageLog> ApiKeyUsageLogs => Set<ApiKeyUsageLog>();
    public DbSet<ApiKeyDailyStats> ApiKeyDailyStats => Set<ApiKeyDailyStats>();
    public DbSet<ApiKeyScopeChangeLog> ApiKeyScopeChangeLogs => Set<ApiKeyScopeChangeLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntegrationsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);

        // WebhookDeliveryLog carries no literal "TenantId" property of its own — it has
        // EventTenantId instead (the SUBJECT tenant an event is about, not the owning tenant),
        // so the generic reflection-based ApplyTenantFilters sweep above does not pick it up.
        // Add an explicit exact-match ambient filter through the owning subscription:
        // - Tenant contexts (CurrentTenantId != null) ONLY see logs for subscriptions owned
        //   by CurrentTenantId — never platform-global (Subscription.TenantId == null) logs.
        // - Platform contexts (CurrentTenantId == null) ONLY see platform-global logs unless
        //   the caller explicitly opts into cross-tenant visibility via .IgnoreQueryFilters()
        //   (e.g., WebhookRetryJob, WebhookLogCleanupJob, GetHealthSummaryAsync).
        modelBuilder
            .Entity<Core.Domain.Entities.WebhookDeliveryLog>()
            .HasQueryFilter(log =>
                (CurrentTenantId == null && log.Subscription.TenantId == null)
                || (CurrentTenantId != null && log.Subscription.TenantId == CurrentTenantId)
            );
    }
}
