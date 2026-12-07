using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provider-agnostic EF Core LINQ seeder that idempotently backfills denormalized
/// <c>TenantId</c> values on <c>InvoiceLineItems</c> from parent <c>Invoices</c> and
/// enforces the fail-closed non-empty <c>TenantId</c> invariant.
/// </summary>
public static class EntitlementsTenantBackfillSeeder
{
    private const int BatchSize = 500;

    /// <summary>
    /// Backfills <c>Guid.Empty</c> <c>TenantId</c> values on <c>InvoiceLineItems</c>
    /// from their parent <c>Invoices</c>, then fails closed if any orphaned
    /// <c>Guid.Empty</c> rows remain.
    /// </summary>
    public static async Task EnsureAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        using var _ = SeedingScope.Begin();

        var totalUpdated = 0;

        while (true)
        {
            var batch = await context
                .InvoiceLineItems.IgnoreQueryFilters()
                .Where(c =>
                    c.TenantId == Guid.Empty
                    && context
                        .Invoices.IgnoreQueryFilters()
                        .Any(p => p.Id == c.InvoiceId && p.TenantId != Guid.Empty)
                )
                .OrderBy(c => c.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            var parentIds = batch.Select(c => c.InvoiceId).Distinct().ToList();
            var parentTenants = await context
                .Invoices.IgnoreQueryFilters()
                .Where(p => parentIds.Contains(p.Id) && p.TenantId != Guid.Empty)
                .Select(p => new { p.Id, p.TenantId })
                .ToDictionaryAsync(p => p.Id, p => p.TenantId, ct);

            var batchUpdated = 0;
            foreach (var row in batch)
            {
                if (parentTenants.TryGetValue(row.InvoiceId, out var tenantId))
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

        if (
            await context
                .InvoiceLineItems.IgnoreQueryFilters()
                .AnyAsync(x => x.TenantId == Guid.Empty, ct)
        )
        {
            throw new InvalidOperationException(
                "Tier C RLS backfill left orphaned Guid.Empty TenantId rows in Entitlements.InvoiceLineItems."
            );
        }

        if (totalUpdated > 0)
        {
            logger.LogInformation(
                "Backfilled Tier C TenantId values for Entitlements ({LineItemRows} InvoiceLineItems).",
                totalUpdated
            );
        }
    }
}
