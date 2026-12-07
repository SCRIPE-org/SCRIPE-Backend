using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provider-agnostic EF Core LINQ seeder that idempotently backfills denormalized
/// <c>TenantId</c> values on Compliance Tier C child entities from their parent
/// <c>DataSubjectRequest</c> records after schema migrations.
/// </summary>
public static class ComplianceTenantBackfillSeeder
{
    private const int BatchSize = 500;

    /// <summary>
    /// Backfills missing <c>TenantId</c> values on <c>DsrStatusHistories</c> and
    /// <c>DsrModuleExecutions</c> from parent <c>DataSubjectRequests</c> in bounded batches.
    /// </summary>
    public static async Task EnsureAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        using var _ = SeedingScope.Begin();

        var historyUpdated = await BackfillFromDsrAsync(
            context,
            context
                .DsrStatusHistories.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && context
                        .DataSubjectRequests.IgnoreQueryFilters()
                        .Any(p => p.Id == c.DataSubjectRequestId && p.TenantId != null)
                )
                .OrderBy(c => c.Id),
            c => c.DataSubjectRequestId,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        var executionUpdated = await BackfillFromDsrAsync(
            context,
            context
                .DsrModuleExecutions.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == null
                    && context
                        .DataSubjectRequests.IgnoreQueryFilters()
                        .Any(p => p.Id == c.DataSubjectRequestId && p.TenantId != null)
                )
                .OrderBy(c => c.Id),
            c => c.DataSubjectRequestId,
            (c, tenantId) => c.TenantId = tenantId,
            ct
        );

        if (historyUpdated > 0 || executionUpdated > 0)
        {
            logger.LogInformation(
                "Backfilled Tier C TenantId values for Compliance ({HistoryRows} DsrStatusHistories, {ExecutionRows} DsrModuleExecutions).",
                historyUpdated,
                executionUpdated
            );
        }
    }

    private static async Task<int> BackfillFromDsrAsync<TEntity>(
        ComplianceDbContext context,
        IQueryable<TEntity> pendingQuery,
        Func<TEntity, Guid> getParentId,
        Action<TEntity, Guid> setTenantId,
        CancellationToken ct
    )
        where TEntity : class
    {
        var totalUpdated = 0;

        while (true)
        {
            var batch = await pendingQuery.Take(BatchSize).ToListAsync(ct);
            if (batch.Count == 0)
            {
                break;
            }

            var parentIds = batch.Select(getParentId).Distinct().ToList();
            var parentTenants = await context
                .DataSubjectRequests.IgnoreQueryFilters()
                .Where(p => parentIds.Contains(p.Id) && p.TenantId != null)
                .Select(p => new { p.Id, TenantId = p.TenantId!.Value })
                .ToDictionaryAsync(p => p.Id, p => p.TenantId, ct);

            var batchUpdated = 0;
            foreach (var row in batch)
            {
                if (parentTenants.TryGetValue(getParentId(row), out var tenantId))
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
}
