using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Marketplace.Application.Services;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Services;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.BackgroundJobs;

/// <summary>
/// Monthly payout batch job for marketplace developers.
/// Aggregates eligible completed purchase revenue per developer profile and currency for the previous calendar month,
/// creates DeveloperPayout records (net of platform commission -- see
/// <see cref="MarketplaceCommissionRateResolver"/>), and marks them as pending for manual or
/// automated settlement.
///
/// <para><b>Schedule:</b> 1st of every month at 2:00 AM UTC.</para>
/// <para><b>Idempotency:</b> Skips developer/currency/period keys that already have a payout; a database unique index prevents duplicate keys under concurrent batches.</para>
/// <para><b>G26 Fix:</b> Uses <see cref="ILockProvider"/> distributed lock to prevent concurrent execution
/// across horizontally-scaled instances.</para>
/// </summary>
public class PayoutBatchJob(
    MarketplaceDbContext context,
    IDistributedLock distributedLock,
    MarketplaceCommissionRateResolver rateResolver,
    ILogger<PayoutBatchJob> logger
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "marketplace-payout-batch";

    /// <inheritdoc />
    public string CronExpression => "0 2 1 * *"; // 1st of every month at 02:00 UTC

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        // G26: Acquire distributed lock — only one instance can run payout processing at a time
        await using var @lock = await distributedLock.TryAcquireAsync(
            "marketplace:payout-batch-job",
            TimeSpan.FromMinutes(30),
            ct
        );
        if (@lock is null)
        {
            logger.LogWarning(
                "PayoutBatchJob: Could not acquire distributed lock. Another instance is already running. Skipping."
            );
            return;
        }

        var now = DateTime.UtcNow;
        var periodStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(
            -1
        );
        var nextPeriodStart = periodStart.AddMonths(1);
        var periodEnd = nextPeriodStart.AddTicks(-1);

        logger.LogInformation(
            "Starting payout batch for period {PeriodStart:yyyy-MM-dd} to {PeriodEnd:yyyy-MM-dd}",
            periodStart,
            periodEnd
        );

        // IgnoreQueryFilters: this job runs with no HttpContext, so MarketplaceDbContext's
        // tenant global filter would otherwise only match TenantId == null purchases —
        // silently excluding every real tenant's revenue from the monthly payout calculation.
        // Get developers who have purchases in the period but no payout yet
        var developerRevenue = await context
            .AppPurchases.IgnoreQueryFilters()
            .Where(p =>
                !p.IsDeleted
                && p.Status == "Completed"
                && p.PurchaseDate >= periodStart
                && p.PurchaseDate < nextPeriodStart
            )
            .GroupBy(p => new { p.AppListing!.DeveloperProfileId, p.Currency })
            .Select(g => new
            {
                g.Key.DeveloperProfileId,
                g.Key.Currency,
                TotalAmount = g.Sum(p => p.AmountPaid),
            })
            .ToListAsync(ct);

        // Same IgnoreQueryFilters rationale as above: no ambient tenant in this job.
        var developerTenants = await context
            .DeveloperProfiles.IgnoreQueryFilters()
            .Where(d =>
                developerRevenue.Select(r => r.DeveloperProfileId).Distinct().Contains(d.Id)
            )
            .Select(d => new
            {
                d.Id,
                d.TenantId,
                d.CommissionRateOverride,
            })
            .ToDictionaryAsync(d => d.Id, ct);

        var existingPayouts = await context
            .DeveloperPayouts.Where(p => p.PeriodStart == periodStart && p.PeriodEnd == periodEnd)
            .Select(p => new { p.DeveloperProfileId, p.Currency })
            .ToListAsync(ct);
        var existingPayoutKeys = existingPayouts
            .Select(p => (p.DeveloperProfileId, p.Currency))
            .ToHashSet();

        var newPayouts = developerRevenue
            .Where(r =>
                !existingPayoutKeys.Contains((r.DeveloperProfileId, r.Currency))
                && r.TotalAmount > 0
            )
            .ToList();

        decimal totalNet = 0;
        foreach (var revenue in newPayouts)
        {
            // A purchase can only exist for a DeveloperProfileId that exists (FK), but guard
            // anyway rather than throwing mid-batch over one bad row.
            if (!developerTenants.TryGetValue(revenue.DeveloperProfileId, out var developer))
            {
                logger.LogWarning(
                    "Skipping payout for DeveloperProfileId {DeveloperProfileId}: profile not found.",
                    revenue.DeveloperProfileId
                );
                continue;
            }

            var rate = await rateResolver.ResolveRateAsync(
                developer.TenantId,
                developer.CommissionRateOverride,
                ct
            );
            var (commissionAmount, netAmount) = CommissionMath.Split(revenue.TotalAmount, rate);
            totalNet += netAmount;

            context.DeveloperPayouts.Add(
                new Marketplace.Domain.Entities.DeveloperPayout
                {
                    Id = Guid.NewGuid(),
                    DeveloperProfileId = revenue.DeveloperProfileId,
                    GrossAmount = revenue.TotalAmount,
                    CommissionRate = rate,
                    CommissionAmount = commissionAmount,
                    Amount = netAmount,
                    Currency = revenue.Currency,
                    PeriodStart = periodStart,
                    PeriodEnd = periodEnd,
                    Status = PayoutStatus.Pending,
                }
            );
        }

        if (newPayouts.Count > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Created {Count} payout records totaling {Total:C} net for period {Period:yyyy-MM}",
                newPayouts.Count,
                totalNet,
                periodStart
            );
        }
        else
        {
            logger.LogInformation(
                "No new payouts to create for period {Period:yyyy-MM}",
                periodStart
            );
        }
    }
}
