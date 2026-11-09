using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.BackgroundJobs;

/// <summary>
/// Deletes expired P-9 prior-value snapshots.
///
/// <para>
/// This job is what makes the snapshot store's retention promise real. Without it every field type
/// change ever performed would leave a permanent plaintext copy of the values it touched, across every
/// tenant, with no read path to audit it and no reason for it to exist. A snapshot past its window is
/// not a safety net any more: it cannot be used for a rollback, and it is still somebody's data.
/// </para>
///
/// <para>
/// Deliberately separate from <see cref="CustomFieldsSoftDeleteCleanupJob"/>, which sweeps
/// <c>ISoftDeletable</c> rows on a generic retention period. Snapshots are never soft-deleted — they
/// are live rows that expire, on a much shorter clock, and folding them into a 30-day generic sweep
/// would quadruple how long they survive.
/// </para>
/// </summary>
[JobOwnership("CustomFields")]
public class FieldValueSnapshotPurgeJob(
    CustomFieldsDbContext context,
    IDateTimeProvider clock,
    ILogger<FieldValueSnapshotPurgeJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "custom-fields-value-snapshot-purge";

    /// <summary>
    /// Hourly, not daily. The retention window is measured in days, so a daily sweep would let a
    /// snapshot outlive its window by up to a further day — a noticeable fraction of a short window.
    /// Hourly keeps the overshoot to something the window can absorb.
    /// </summary>
    public string CronExpression => "0 * * * *";

    /// <summary>
    /// One pass deletes at most this many rows. A type change over a large table can capture hundreds
    /// of thousands of snapshots that all expire in the same hour, and an unbounded delete would hold a
    /// long transaction over them. The job runs hourly, so a backlog drains over several passes, and
    /// the log line below is how an operator sees one that is not shrinking.
    /// </summary>
    private const int BatchSize = 1000;

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;

        // IgnoreQueryFilters, because this job has no tenant context: without it the ambient filter
        // would match only null-tenant snapshots and every real tenant's expired rows would live
        // forever while the job reported success.
        //
        // ExecuteDeleteAsync rather than RemoveRange, because these rows must actually leave the table.
        // FieldValueSnapshot inherits the auditable soft-delete columns, and BaseDbContext turns a
        // tracked Delete into Modified + IsDeleted = true — which would leave the plaintext prior value
        // sitting in the table with a flag set, satisfying nothing this job exists for.
        // ExecuteDeleteAsync bypasses the change tracker entirely and issues a real DELETE.
        //
        // The consequence, stated rather than discovered later: the EF in-memory provider cannot execute
        // ExecuteDeleteAsync, so this method is not exercisable by the in-memory unit tests. The
        // expiry QUERY is testable and is tested; the delete itself needs a real provider.
        var deleted = await context
            .FieldValueSnapshots.IgnoreQueryFilters()
            .Where(s => s.ExpiresAtUtc <= now)
            .OrderBy(s => s.ExpiresAtUtc)
            .Take(BatchSize)
            .ExecuteDeleteAsync(ct);

        if (deleted == 0)
        {
            return;
        }

        logger.LogInformation(
            "[{JobId}] Purged {Count} expired value snapshots as of {Now:O}. {Note}",
            JobId,
            deleted,
            now,
            deleted == BatchSize
                ? "The batch was full, so a backlog remains and the next pass will continue it."
                : "No backlog remains."
        );
    }
}
