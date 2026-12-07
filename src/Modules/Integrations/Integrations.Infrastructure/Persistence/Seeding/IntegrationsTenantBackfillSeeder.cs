using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Integrations.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provider-agnostic EF Core LINQ seeder that idempotently backfills denormalized
/// <c>TenantId</c> values on Integrations Tier C child tables from parent
/// <c>WebhookSubscriptions</c> and <c>ApiKeys</c>, and enforces fail-closed orphan checks.
/// </summary>
public static class IntegrationsTenantBackfillSeeder
{
    private const int BatchSize = 500;

    /// <summary>
    /// Backfills missing <c>TenantId</c> values on <c>WebhookDeliveryLogs</c>,
    /// <c>ApiKeyUsageLogs</c>, <c>ApiKeyScopeChangeLogs</c>, and <c>ApiKeyDailyStats</c>,
    /// failing closed if any strict API-key child rows retain <c>Guid.Empty</c>.
    /// </summary>
    public static async Task EnsureAsync(
        IntegrationsDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        using var _ = SeedingScope.Begin();

        var deliveryUpdated = await BackfillWebhookDeliveryLogsAsync(context, ct);
        var usageUpdated = await BackfillApiKeyChildrenAsync(
            context,
            context.ApiKeyUsageLogs,
            x => x.TenantId,
            x => x.ApiKeyId,
            x => x.Id,
            (x, tenantId) => x.TenantId = tenantId,
            ct
        );
        var scopeChangeUpdated = await BackfillApiKeyChildrenAsync(
            context,
            context.ApiKeyScopeChangeLogs,
            x => x.TenantId,
            x => x.ApiKeyId,
            x => x.Id,
            (x, tenantId) => x.TenantId = tenantId,
            ct
        );
        var dailyStatsUpdated = await BackfillApiKeyChildrenAsync(
            context,
            context.ApiKeyDailyStats,
            x => x.TenantId,
            x => x.ApiKeyId,
            x => x.Id,
            (x, tenantId) => x.TenantId = tenantId,
            ct
        );

        await EnsureNoOrphanEmptyTenantIdsAsync(context, ct);

        if (
            deliveryUpdated > 0
            || usageUpdated > 0
            || scopeChangeUpdated > 0
            || dailyStatsUpdated > 0
        )
        {
            logger.LogInformation(
                "Backfilled Tier C TenantId values for Integrations ({DeliveryRows} WebhookDeliveryLogs, {UsageRows} ApiKeyUsageLogs, {ScopeChangeRows} ApiKeyScopeChangeLogs, {DailyStatsRows} ApiKeyDailyStats).",
                deliveryUpdated,
                usageUpdated,
                scopeChangeUpdated,
                dailyStatsUpdated
            );
        }
    }

    private static async Task EnsureNoOrphanEmptyTenantIdsAsync(
        IntegrationsDbContext context,
        CancellationToken ct
    )
    {
        if (
            await context
                .ApiKeyUsageLogs.IgnoreQueryFilters()
                .AnyAsync(x => x.TenantId == Guid.Empty, ct)
        )
        {
            throw new InvalidOperationException(
                "Tier C RLS backfill left orphaned Guid.Empty TenantId rows in Integrations.ApiKeyUsageLogs."
            );
        }

        if (
            await context
                .ApiKeyScopeChangeLogs.IgnoreQueryFilters()
                .AnyAsync(x => x.TenantId == Guid.Empty, ct)
        )
        {
            throw new InvalidOperationException(
                "Tier C RLS backfill left orphaned Guid.Empty TenantId rows in Integrations.ApiKeyScopeChangeLogs."
            );
        }

        if (
            await context
                .ApiKeyDailyStats.IgnoreQueryFilters()
                .AnyAsync(x => x.TenantId == Guid.Empty, ct)
        )
        {
            throw new InvalidOperationException(
                "Tier C RLS backfill left orphaned Guid.Empty TenantId rows in Integrations.ApiKeyDailyStats."
            );
        }
    }

    private static async Task<int> BackfillWebhookDeliveryLogsAsync(
        IntegrationsDbContext context,
        CancellationToken ct
    )
    {
        var totalUpdated = 0;

        while (true)
        {
            var batch = await context
                .WebhookDeliveryLogs.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && context
                        .WebhookSubscriptions.IgnoreQueryFilters()
                        .Any(p => p.Id == c.SubscriptionId && p.TenantId != null)
                )
                .OrderBy(c => c.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            var parentIds = batch.Select(c => c.SubscriptionId).Distinct().ToList();
            var parentTenants = await context
                .WebhookSubscriptions.IgnoreQueryFilters()
                .Where(p => parentIds.Contains(p.Id) && p.TenantId != null)
                .Select(p => new { p.Id, TenantId = p.TenantId!.Value })
                .ToDictionaryAsync(p => p.Id, p => p.TenantId, ct);

            var batchUpdated = 0;
            foreach (var row in batch)
            {
                if (parentTenants.TryGetValue(row.SubscriptionId, out var tenantId))
                {
                    row.TenantId = tenantId;
                    batchUpdated++;
                }
            }

            if (batchUpdated == 0)
            {
                break;
            }

            await context.SaveChangesAsync(ct);
            totalUpdated += batchUpdated;
        }

        return totalUpdated;
    }

    private static async Task<int> BackfillApiKeyChildrenAsync<TChild>(
        IntegrationsDbContext context,
        DbSet<TChild> childSet,
        System.Linq.Expressions.Expression<Func<TChild, Guid>> tenantIdSelector,
        System.Linq.Expressions.Expression<Func<TChild, Guid>> apiKeyIdSelector,
        System.Linq.Expressions.Expression<Func<TChild, Guid>> idSelector,
        Action<TChild, Guid> setTenantId,
        CancellationToken ct
    )
        where TChild : class
    {
        var totalUpdated = 0;
        var getApiKeyId = apiKeyIdSelector.Compile();

        // Build clean LINQ predicates using direct DbSet queries below if expression composition is complex,
        // or resolve matching ApiKeyIds first via simple provider-agnostic queries.
        while (true)
        {
            var candidateBatch = await childSet
                .IgnoreQueryFilters()
                .Where(BuildEmptyTenantPredicate(tenantIdSelector))
                .OrderBy(idSelector)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (candidateBatch.Count == 0)
            {
                break;
            }

            var apiKeyIds = candidateBatch.Select(getApiKeyId).Distinct().ToList();
            var parentTenants = await context
                .ApiKeys.IgnoreQueryFilters()
                .Where(p => apiKeyIds.Contains(p.Id) && p.TenantId != Guid.Empty)
                .Select(p => new { p.Id, p.TenantId })
                .ToDictionaryAsync(p => p.Id, p => p.TenantId, ct);

            var batchUpdated = 0;
            foreach (var row in candidateBatch)
            {
                if (parentTenants.TryGetValue(getApiKeyId(row), out var tenantId))
                {
                    setTenantId(row, tenantId);
                    batchUpdated++;
                }
            }

            if (batchUpdated == 0)
            {
                break;
            }

            await context.SaveChangesAsync(ct);
            totalUpdated += batchUpdated;
        }

        return totalUpdated;
    }

    private static System.Linq.Expressions.Expression<
        Func<TChild, bool>
    > BuildEmptyTenantPredicate<TChild>(
        System.Linq.Expressions.Expression<Func<TChild, Guid>> tenantIdSelector
    )
    {
        var param = tenantIdSelector.Parameters[0];
        var body = System.Linq.Expressions.Expression.Equal(
            tenantIdSelector.Body,
            System.Linq.Expressions.Expression.Constant(Guid.Empty)
        );
        return System.Linq.Expressions.Expression.Lambda<Func<TChild, bool>>(body, param);
    }
}
