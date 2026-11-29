using Core.Infrastructure.BackgroundJobs;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily install count aggregation job for marketplace analytics.
/// Takes a daily snapshot of each app listing's ActiveInstalls and TotalInstalls counters
/// and stores them in the AppInstallCounts table for historical trending.
///
/// <para><b>Schedule:</b> Daily at 1:00 AM UTC.</para>
/// <para><b>Idempotency:</b> Skips listings that already have a snapshot for today.</para>
/// </summary>
public class InstallCountAggregationJob(
    MarketplaceDbContext context,
    ILogger<InstallCountAggregationJob> logger
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "marketplace-install-count-aggregation";

    /// <inheritdoc />
    public string CronExpression => "0 1 * * *"; // Daily at 01:00 UTC

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var today = DateTime.UtcNow.Date;

        // Check which listings already have a snapshot for today
        var existingSnapshots = await context
            .AppInstallCounts.Where(ic => ic.Date == today)
            .Select(ic => ic.AppListingId)
            .ToListAsync(ct);

        // Get all published listings that don't have today's snapshot
        var listings = await context
            .AppListings.Where(l => l.IsPublished && !l.IsDeleted)
            .Where(l => !existingSnapshots.Contains(l.Id))
            .Select(l => new
            {
                l.Id,
                l.ActiveInstalls,
                l.TotalInstalls,
            })
            .ToListAsync(ct);

        foreach (var listing in listings)
        {
            context.AppInstallCounts.Add(
                new Marketplace.Domain.Entities.AppInstallCount
                {
                    Id = Guid.NewGuid(),
                    AppListingId = listing.Id,
                    NetInstalls = 0, // Delta is zero at snapshot time; updated by purchase/uninstall events
                    TotalActiveInstalls = listing.ActiveInstalls,
                    Date = today,
                }
            );
        }

        if (listings.Count > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Captured install count snapshots for {Count} listings on {Date:yyyy-MM-dd}",
                listings.Count,
                today
            );
        }
        else
        {
            logger.LogDebug("No new install count snapshots needed for {Date:yyyy-MM-dd}", today);
        }
    }
}
