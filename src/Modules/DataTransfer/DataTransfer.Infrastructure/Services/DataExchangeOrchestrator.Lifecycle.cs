using System.Text.Json;
using Core.Application.DataExchange;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Background job dequeueing, ambient actor/tenant restoration, and 24-hour expired artifact purging
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Picks up and executes up to five oldest queued import or export jobs across tenants.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Number of jobs processed without cancellation.</returns>
    public async Task<int> ProcessPendingJobsAsync(CancellationToken ct = default)
    {
        // Background worker scopes run outside HttpContext with CurrentTenantId == null until the
        // claimed job's ActorSnapshotJson / TenantId restores DataExchangeAmbientContext.
        var pendingJobs = await _db.Jobs
            .IgnoreQueryFilters()
            .Where(j =>
                !j.IsDeleted
                && j.Status == DataTransferJobStatus.Queued
                && (j.Kind == DataTransferJobKind.Export || j.SourceBlobKey != null)
            )
            .OrderBy(j => j.CreatedAt)
            .Take(5)
            .ToListAsync(ct);

        var count = 0;
        foreach (var job in pendingJobs)
        {
            if (ct.IsCancellationRequested)
                break;

            if (await ExecuteClaimedJobAsync(job, ct))
                count++;
        }

        return count;
    }

    /// <summary>
    /// Executes a single queued Data Exchange job inside its captured tenant and actor snapshot.
    /// </summary>
    /// <param name="jobId">Identifier of the queued job to process.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>true</c> if the job ran without cancellation; otherwise <c>false</c>.</returns>
    public async Task<bool> ProcessSingleJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                j => !j.IsDeleted && j.Id == jobId && j.Status == DataTransferJobStatus.Queued,
                ct
            );
        if (job is null)
            return false;

        return await ExecuteClaimedJobAsync(job, ct);
    }

    /// <summary>
    /// Deletes expired source, rejected, and export blobs older than 24 hours and clears blob keys on job records.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Count of job records cleaned up.</returns>
    public async Task<int> CleanupExpiredArtifactsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiredJobs = await _db.Jobs
            .IgnoreQueryFilters()
            .Where(j =>
                !j.IsDeleted
                && j.ExpiresAtUtc <= now
                && (j.SourceBlobKey != null || j.RejectedBlobKey != null || j.ExportBlobKey != null)
            )
            .Take(100)
            .ToListAsync(ct);

        var cleaned = 0;
        foreach (var job in expiredJobs)
        {
            if (!string.IsNullOrWhiteSpace(job.SourceBlobKey))
                await _blobStorage.DeleteAsync(BlobContainer, job.SourceBlobKey, ct);
            if (!string.IsNullOrWhiteSpace(job.RejectedBlobKey))
                await _blobStorage.DeleteAsync(BlobContainer, job.RejectedBlobKey, ct);
            if (!string.IsNullOrWhiteSpace(job.ExportBlobKey))
                await _blobStorage.DeleteAsync(BlobContainer, job.ExportBlobKey, ct);

            job.SourceBlobKey = null;
            job.RejectedBlobKey = null;
            job.ExportBlobKey = null;
            job.RowVersion = Guid.NewGuid().ToByteArray();
            cleaned++;
        }

        if (cleaned > 0)
            await _db.SaveChangesAsync(ct);

        return cleaned;
    }

    private async Task<bool> ExecuteClaimedJobAsync(DataTransferJob job, CancellationToken ct)
    {
        if (job.Status != DataTransferJobStatus.Queued)
            return false;

        var snapshot = ResolveWorkerActorSnapshot(job);
        IDisposable? ambientScope = snapshot is not null ? DataExchangeAmbientContext.Begin(snapshot) : null;
        try
        {
            if (job.Kind == DataTransferJobKind.Export)
                await ExecuteExportJobCoreAsync(job, ct);
            else
                await ExecuteJobCoreAsync(job, ct);

            return job.Status != DataTransferJobStatus.Cancelled;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogInformation("Queued DataTransfer job {JobId} was cancelled mid-execution.", job.Id);
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);

            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, job.CreatedRows, CancellationToken.None);
            return false;
        }
        catch (Exception ex)
        {
            try
            {
                await _db.Entry(job).ReloadAsync(CancellationToken.None);
            }
            catch
            {
                // Keep existing tracked entity if store reload fails transiently
            }

            if (job.Status == DataTransferJobStatus.Cancelled)
            {
                _logger.LogInformation("Queued DataTransfer job {JobId} was concurrently cancelled; preserving Cancelled state.", job.Id);
                await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);

                if (job.QuotaLeaseId.HasValue)
                    await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, job.CreatedRows, CancellationToken.None);
                return false;
            }

            _logger.LogError(ex, "Queued DataTransfer job {JobId} failed.", job.Id);
            await SaveFailedJobSafeAsync(job, "Unexpected processing failure. Quota hold has been released.", CancellationToken.None);

            if (job.QuotaLeaseId.HasValue)
            {
                var committedCount = job.Status == DataTransferJobStatus.Cancelled ? job.CreatedRows : 0;
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, committedCount, CancellationToken.None);
            }
            return false;
        }
        finally
        {
            ambientScope?.Dispose();
        }
    }

    private static DataTransferActorSnapshot? ResolveWorkerActorSnapshot(DataTransferJob job)
    {
        DataTransferActorSnapshot? snapshot = null;
        if (!string.IsNullOrWhiteSpace(job.ActorSnapshotJson))
            snapshot = JsonSerializer.Deserialize<DataTransferActorSnapshot>(job.ActorSnapshotJson, JsonOpts);

        if (snapshot is not null)
        {
            if (job.TenantId.HasValue && (snapshot.ContextTenantId ?? snapshot.ClaimTenantId) != job.TenantId)
                snapshot = snapshot with { ContextTenantId = job.TenantId };
            return snapshot;
        }

        if (!job.TenantId.HasValue)
            return null;

        return new DataTransferActorSnapshot(
            UserId: job.CreatedBy ?? Guid.Empty,
            Username: "system-worker",
            IsAdmin: true,
            IsSuperAdmin: false,
            IsSystemProtectedAdmin: false,
            ClaimTenantId: job.TenantId,
            ContextTenantId: job.TenantId,
            TenantHierarchyPath: null,
            IncludeChildTenants: false,
            IpAddress: null,
            UserAgent: "DataTransferWorker",
            Roles: [],
            Permissions: []
        );
    }
}
