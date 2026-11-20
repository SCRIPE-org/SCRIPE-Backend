using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the Venue module.
/// Automatically discovers all ISoftDeletable entities in VenueDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
/// </summary>
public class VenueSoftDeleteCleanupJob : SoftDeleteCleanupJob<VenueDbContext>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VenueSoftDeleteCleanupJob"/> class.
    /// </summary>
    /// <param name="context">The Venue module DbContext.</param>
    /// <param name="options">Soft-delete cleanup retention options.</param>
    /// <param name="logger">Diagnostic logger.</param>
    public VenueSoftDeleteCleanupJob(
        VenueDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<VenueSoftDeleteCleanupJob> logger
    )
        : base(context, options, logger) { }

    /// <inheritdoc />
    public override string JobId => "venue-soft-delete-cleanup";
}
