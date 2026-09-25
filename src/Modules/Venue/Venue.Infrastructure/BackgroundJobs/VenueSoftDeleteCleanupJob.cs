using Core.Infrastructure.BackgroundJobs;
using Venue.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Venue.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the Venue module.
/// Automatically discovers all ISoftDeletable entities in VenueDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
/// </summary>
public class VenueSoftDeleteCleanupJob : SoftDeleteCleanupJob<VenueDbContext>
{
    public VenueSoftDeleteCleanupJob(
        VenueDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<VenueSoftDeleteCleanupJob> logger)
        : base(context, options, logger)
    {
    }

    public override string JobId => "venue-soft-delete-cleanup";
}
