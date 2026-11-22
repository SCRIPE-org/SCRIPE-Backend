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
        // EventTenantId instead, a deliberately different concept (the SUBJECT tenant an
        // event is about, not an owning tenant; see WebhookDeliveryLog.cs), so the generic
        // reflection-based ApplyTenantFilters sweep above cannot and does not pick it up.
        // Every current read path re-derives and checks the parent WebhookSubscription's
        // tenant manually before returning a log to a caller, which is correct today, but
        // leaves the repository itself with zero structural protection (WebhookRepository.
        // GetDeliveryLogByIdAsync applies no filter of its own at all). Add an explicit
        // ambient filter through the owning subscription so this is safe by construction
        // instead of by caller discipline — same "tenantId == null || tenantId == current"
        // shape ApplyTenantFilterForEntity uses, just resolved via the FK navigation instead
        // of a direct column since WebhookDeliveryLog doesn't own a real tenant column.
        //
        // Background jobs that legitimately need to see delivery logs across every tenant
        // (WebhookRetryJob's due-retry poll, WebhookLogCleanupJob's retention sweep) run with
        // no ambient tenant context, so CurrentTenantId is null there — WITHOUT an explicit
        // .IgnoreQueryFilters() they would silently collapse to "subscription.TenantId ==
        // null" only, i.e. global-scope subscriptions, permanently starving every real
        // tenant's retries/cleanup. This is the exact "NEW-P0-4" failure shape already fixed
        // once for WebhookSubscription itself (see WebhookRetryJob.cs) — both repository
        // methods behind those jobs (GetDueRetriesAsync, CleanupOldLogsAsync) and the two
        // system-wide log queries inside GetHealthSummaryAsync have been given
        // .IgnoreQueryFilters() alongside this change for exactly that reason.
        modelBuilder
            .Entity<Core.Domain.Entities.WebhookDeliveryLog>()
            .HasQueryFilter(log =>
                log.Subscription.TenantId == null || log.Subscription.TenantId == CurrentTenantId
            );
    }
}
