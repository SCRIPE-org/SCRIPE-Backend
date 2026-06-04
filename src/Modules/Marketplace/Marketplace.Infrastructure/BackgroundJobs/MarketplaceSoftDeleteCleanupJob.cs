using Core.Infrastructure.BackgroundJobs;
using Marketplace.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Marketplace.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the Marketplace module.
///
/// Automatically discovers all ISoftDeletable entities in MarketplaceDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
///
/// Override PreCleanupAsync() or GetCustomCleanupOrder() if you need
/// module-specific logic (e.g., unlocking guardian flags, custom FK ordering).
///
/// Configuration: "BackgroundJobs:SoftDeleteCleanup" in appsettings.json
/// Default schedule: 3:00 AM daily, 30-day retention, 1000 batch size.
/// </summary>
public class MarketplaceSoftDeleteCleanupJob : SoftDeleteCleanupJob<MarketplaceDbContext>
{
    /// <summary>
    /// Initializes the cleanup job with the Marketplace context, options, and logger.
    /// </summary>
    /// <param name="context">The Marketplace database context for entity discovery and deletion.</param>
    /// <param name="options">Configurable cleanup options (retention days, batch size, schedule).</param>
    /// <param name="logger">Logger for cleanup progress and error reporting.</param>
    public MarketplaceSoftDeleteCleanupJob(
        MarketplaceDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<MarketplaceSoftDeleteCleanupJob> logger)
        : base(context, options, logger)
    {
    }

    /// <summary>Gets the unique job identifier for scheduler registration and appsettings override.</summary>
    public override string JobId => "marketplace-soft-delete-cleanup";

    // Override these methods if you need module-specific cleanup logic:
    //
    // protected override Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct)
    //     => Task.CompletedTask;
    //
    // protected override IReadOnlyList<Type>? GetCustomCleanupOrder()
    //     => null; // null = use automatic FK-based topological sort
}