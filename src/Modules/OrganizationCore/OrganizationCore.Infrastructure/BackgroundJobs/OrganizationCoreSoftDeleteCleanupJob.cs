using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the OrganizationCore module.
///
/// Automatically discovers all ISoftDeletable entities in OrganizationCoreDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
///
/// Override PreCleanupAsync() or GetCustomCleanupOrder() if you need
/// module-specific logic (e.g., unlocking guardian flags, custom FK ordering).
///
/// Configuration: "BackgroundJobs:SoftDeleteCleanup" in appsettings.json
/// Default schedule: 3:00 AM daily, 30-day retention, 1000 batch size.
/// </summary>
[JobOwnership("OrganizationCore")]
public class OrganizationCoreSoftDeleteCleanupJob : SoftDeleteCleanupJob<OrganizationCoreDbContext>
{
    public OrganizationCoreSoftDeleteCleanupJob(
        OrganizationCoreDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<OrganizationCoreSoftDeleteCleanupJob> logger
    )
        : base(context, options, logger) { }

    public override string JobId => "organization-core-soft-delete-cleanup";

    // Override these methods if you need module-specific cleanup logic:
    //
    // protected override Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct)
    //     => Task.CompletedTask;
    //
    // protected override IReadOnlyList<Type>? GetCustomCleanupOrder()
    //     => null; // null = use automatic FK-based topological sort
}
