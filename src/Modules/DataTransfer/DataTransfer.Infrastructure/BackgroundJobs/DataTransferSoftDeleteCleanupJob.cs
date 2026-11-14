using Core.Infrastructure.BackgroundJobs;
using DataTransfer.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataTransfer.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the DataTransfer module.
///
/// Automatically discovers all ISoftDeletable entities in DataTransferDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
///
/// Override PreCleanupAsync() or GetCustomCleanupOrder() if you need
/// module-specific logic (e.g., unlocking guardian flags, custom FK ordering).
///
/// Configuration: "BackgroundJobs:SoftDeleteCleanup" in appsettings.json
/// Default schedule: 3:00 AM daily, 30-day retention, 1000 batch size.
/// </summary>
public class DataTransferSoftDeleteCleanupJob : SoftDeleteCleanupJob<DataTransferDbContext>
{
    public DataTransferSoftDeleteCleanupJob(
        DataTransferDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<DataTransferSoftDeleteCleanupJob> logger)
        : base(context, options, logger)
    {
    }

    public override string JobId => "data-transfer-soft-delete-cleanup";

    // Override these methods if you need module-specific cleanup logic:
    //
    // protected override Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct)
    //     => Task.CompletedTask;
    //
    // protected override IReadOnlyList<Type>? GetCustomCleanupOrder()
    //     => null; // null = use automatic FK-based topological sort
}