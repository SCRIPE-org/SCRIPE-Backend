using Core.Infrastructure.BackgroundJobs;
using FacilityOperations.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FacilityOperations.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the FacilityOperations module.
///
/// Automatically discovers all ISoftDeletable entities in FacilityOperationsDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
///
/// Override PreCleanupAsync() or GetCustomCleanupOrder() if you need
/// module-specific logic (e.g., unlocking guardian flags, custom FK ordering).
///
/// Configuration: "BackgroundJobs:SoftDeleteCleanup" in appsettings.json
/// Default schedule: 3:00 AM daily, 30-day retention, 1000 batch size.
/// </summary>
public class FacilityOperationsSoftDeleteCleanupJob : SoftDeleteCleanupJob<FacilityOperationsDbContext>
{
    public FacilityOperationsSoftDeleteCleanupJob(
        FacilityOperationsDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<FacilityOperationsSoftDeleteCleanupJob> logger)
        : base(context, options, logger)
    {
    }

    public override string JobId => "facility-operations-soft-delete-cleanup";

    // Override these methods if you need module-specific cleanup logic:
    //
    // protected override Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct)
    //     => Task.CompletedTask;
    //
    // protected override IReadOnlyList<Type>? GetCustomCleanupOrder()
    //     => null; // null = use automatic FK-based topological sort
}