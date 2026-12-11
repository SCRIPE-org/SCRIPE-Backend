using System.Globalization;
using System.Text.Json;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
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
        List<DataTransferJob> pendingJobs;
        using (BeginDataExchangeScope("DataExchangeOrchestrator.ProcessPendingJobs.Dequeue"))
        {
            await RecoverOrphanedRunningJobsAsync(ct);

            // Background worker scopes run outside HttpContext with CurrentTenantId == null until the
            // claimed job's ActorSnapshotJson / TenantId restores DataExchangeAmbientContext.
            pendingJobs = await _db
                .Jobs.IgnoreQueryFilters()
                .Where(j =>
                    !j.IsDeleted
                    && j.Status == DataTransferJobStatus.Queued
                    && j.ImportMode != "Report"
                    && (j.Kind == DataTransferJobKind.Export || j.SourceBlobKey != null)
                )
                .OrderBy(j => j.CreatedAt)
                .Take(5)
                .ToListAsync(ct);
        }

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

    private async Task RecoverOrphanedRunningJobsAsync(CancellationToken ct)
    {
        var timeoutMinutes = Math.Clamp(_options.OrphanJobTimeoutMinutes, 1, 1_440);
        var cutoff = DateTime.UtcNow.AddMinutes(-timeoutMinutes);
        var staleRunning = await _db
            .Jobs.IgnoreQueryFilters()
            .Where(j =>
                !j.IsDeleted
                && j.Status == DataTransferJobStatus.Running
                && (j.ModifiedAt ?? j.StartedAtUtc ?? j.CreatedAt) < cutoff
            )
            .OrderBy(j => j.CreatedAt)
            .Take(20)
            .ToListAsync(ct);

        foreach (var orphan in staleRunning)
        {
            if (ct.IsCancellationRequested)
                break;

            if (_cancellationRegistry is not null && _cancellationRegistry.IsJobActive(orphan.Id))
                continue;

            var recovered = await TrySaveJobMutationAsync(
                orphan,
                j =>
                {
                    j.Status = DataTransferJobStatus.Failed;
                    j.ErrorSummary =
                        "Job terminated unexpectedly or timed out without chunk heartbeat and was recovered by orphan sweep.";
                    j.CompletedAtUtc ??= DateTime.UtcNow;
                    j.ModifiedAt = DateTime.UtcNow;
                },
                applyOnConcurrentCancel: j =>
                {
                    j.CompletedAtUtc ??= DateTime.UtcNow;
                    j.ModifiedAt = DateTime.UtcNow;
                },
                ct,
                expectedPreMutationStatus: DataTransferJobStatus.Running,
                verifyReloadedState: j =>
                    !j.IsDeleted
                    && (j.ModifiedAt ?? j.StartedAtUtc ?? j.CreatedAt) < cutoff
                    && (_cancellationRegistry is null || !_cancellationRegistry.IsJobActive(j.Id))
            );

            if (!recovered)
                continue;

            var (_, leaseSpecs) = ParseJobPlanAndLeases(orphan);
            if (leaseSpecs.Count > 0)
            {
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    orphan,
                    state: null,
                    useZeroConfirmedCount: false,
                    CancellationToken.None
                );
            }
        }
    }

    /// <summary>
    /// Executes a single queued Data Exchange job inside its captured tenant and actor snapshot.
    /// </summary>
    /// <param name="jobId">Identifier of the queued job to process.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>true</c> if the job ran without cancellation; otherwise <c>false</c>.</returns>
    public async Task<bool> ProcessSingleJobAsync(Guid jobId, CancellationToken ct = default)
    {
        DataTransferJob? job;
        using (BeginDataExchangeScope("DataExchangeOrchestrator.ProcessSingleJob.Lookup"))
        {
            job = await _db
                .Jobs.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    j => !j.IsDeleted && j.Id == jobId && j.Status == DataTransferJobStatus.Queued,
                    ct
                );
        }
        if (job is null)
            return false;

        return await ExecuteClaimedJobAsync(job, ct);
    }

    /// <summary>
    /// Deletes expired 24-hour job artifacts and abandoned inspect staging blobs past configurable retention (default 2 hours).
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Count of cleaned up job records and abandoned staging blobs.</returns>
    public async Task<int> CleanupExpiredArtifactsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var stagingRetentionHours = ResolveStagingRetentionHours();
        var stagingCutoff = DateTimeOffset.UtcNow.AddHours(-stagingRetentionHours);

        var cleaned = 0;
        List<DataTransferJob> expiredJobs;
        HashSet<string> activeStagingKeys;

        using (BeginDataExchangeScope("DataExchangeOrchestrator.CleanupExpiredArtifacts"))
        {
            expiredJobs = await _db
                .Jobs.IgnoreQueryFilters()
                .Where(j =>
                    !j.IsDeleted
                    && j.ExpiresAtUtc <= now
                    && (
                        j.SourceBlobKey != null
                        || j.RejectedBlobKey != null
                        || j.ExportBlobKey != null
                    )
                )
                .Take(100)
                .ToListAsync(ct);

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

            var activeKeysList = await _db
                .Jobs.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(j => !j.IsDeleted && j.SourceBlobKey != null && j.ExpiresAtUtc > now)
                .Select(j => j.SourceBlobKey!)
                .ToListAsync(ct);

            activeStagingKeys = new HashSet<string>(
                activeKeysList,
                StringComparer.OrdinalIgnoreCase
            );
        }

        // Sweep abandoned inspect staging blobs (no active non-expired job reference) past retention.
        var stagingBlobs = await _blobStorage.ListAsync(BlobContainer, "staging/", ct);
        foreach (var blob in stagingBlobs)
        {
            if (ct.IsCancellationRequested)
                break;

            if (activeStagingKeys.Contains(blob.Key))
                continue;

            if (blob.LastModifiedUtc.HasValue && blob.LastModifiedUtc.Value <= stagingCutoff)
            {
                if (await _blobStorage.DeleteAsync(BlobContainer, blob.Key, ct))
                    cleaned++;
            }
        }

        if (_artifactStorage is not null)
        {
            cleaned += await _artifactStorage.DeleteExpiredPrefixAsync(
                BlobContainer,
                "reports/",
                ArtifactStorageCategory.Report,
                TimeSpan.FromHours(
                    _options.ReportRetentionHours > 0 ? _options.ReportRetentionHours : 24.0
                ),
                ct
            );
            cleaned += await _artifactStorage.DeleteExpiredPrefixAsync(
                BlobContainer,
                "dsr/",
                ArtifactStorageCategory.Dsr,
                TimeSpan.FromHours(
                    _options.DsrRetentionHours > 0 ? _options.DsrRetentionHours : 72.0
                ),
                ct
            );
        }

        return cleaned;
    }

    private double ResolveStagingRetentionHours()
    {
        var configured = _configuration?["DataTransfer:StagingRetentionHours"];
        if (
            double.TryParse(
                configured,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var hours
            )
            && hours > 0
            && !double.IsNaN(hours)
            && !double.IsInfinity(hours)
        )
        {
            return hours;
        }

        return _options.StagingRetentionHours > 0 ? _options.StagingRetentionHours : 2.0;
    }

    private async Task<bool> ExecuteClaimedJobAsync(DataTransferJob job, CancellationToken ct)
    {
        if (job.Status != DataTransferJobStatus.Queued)
            return false;

        var snapshot = ResolveWorkerActorSnapshot(job);
        if (snapshot is null)
        {
            await SaveFailedJobSafeAsync(
                job,
                "Queued job cannot execute without a valid actor security snapshot.",
                CancellationToken.None
            );
            if (job.Kind != DataTransferJobKind.Export)
            {
                var (_, leaseSpecs) = ParseJobPlanAndLeases(job);
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: true,
                    CancellationToken.None
                );
            }
            return false;
        }

        var (isActorValid, effectiveSnapshot, denialReason) = await RevalidateQueuedActorAsync(
            job,
            snapshot,
            ct
        );
        if (!isActorValid)
        {
            await SaveFailedJobSafeAsync(
                job,
                denialReason ?? "Actor authorization is no longer valid for this queued job.",
                CancellationToken.None
            );
            if (job.Kind != DataTransferJobKind.Export)
            {
                var (_, leaseSpecs) = ParseJobPlanAndLeases(job);
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: true,
                    CancellationToken.None
                );
            }
            return false;
        }

        IDisposable ambientScope = DataExchangeAmbientContext.Begin(effectiveSnapshot);
        var leaseTracker = new LeaseReconciliationTracker();
        try
        {
            if (job.Kind == DataTransferJobKind.Export)
                await ExecuteExportJobCoreAsync(job, ct);
            else
                await ExecuteJobCoreAsync(job, leaseTracker, ct);

            return job.Status != DataTransferJobStatus.Cancelled;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Queued DataTransfer job {JobId} was cancelled mid-execution.",
                job.Id
            );
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);

            if (!leaseTracker.Reconciled)
            {
                var (_, leaseSpecs) = ParseJobPlanAndLeases(job);
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: false,
                    CancellationToken.None
                );
                leaseTracker.Reconciled = true;
            }
            return false;
        }
        catch (Exception ex)
        {
            try
            {
                using (BeginDataExchangeScope("DataExchangeOrchestrator.ReloadJobOnError"))
                {
                    await _db.Entry(job).ReloadAsync(CancellationToken.None);
                }
            }
            catch
            {
                // Keep existing tracked entity if store reload fails transiently
            }

            if (job.Status == DataTransferJobStatus.Cancelled)
            {
                _logger.LogInformation(
                    "Queued DataTransfer job {JobId} was concurrently cancelled; preserving Cancelled state.",
                    job.Id
                );
                await SaveCancelledJobSafeAsync(
                    job,
                    "Job cancelled by user.",
                    CancellationToken.None
                );

                if (!leaseTracker.Reconciled)
                {
                    var (_, leaseSpecs) = ParseJobPlanAndLeases(job);
                    await ReconcileJobLeasesAsync(
                        leaseSpecs,
                        job,
                        state: null,
                        useZeroConfirmedCount: false,
                        CancellationToken.None
                    );
                    leaseTracker.Reconciled = true;
                }
                return false;
            }

            _logger.LogError(ex, "Queued DataTransfer job {JobId} failed.", job.Id);
            if (job.Status != DataTransferJobStatus.Failed)
                await SaveFailedJobSafeAsync(
                    job,
                    "Unexpected processing failure. Quota hold has been released.",
                    CancellationToken.None
                );

            if (!leaseTracker.Reconciled)
            {
                var (_, leaseSpecs) = ParseJobPlanAndLeases(job);
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: job.Status != DataTransferJobStatus.Cancelled
                        && job.CreatedRows <= 0,
                    CancellationToken.None
                );
                leaseTracker.Reconciled = true;
            }
            return false;
        }
        finally
        {
            ambientScope?.Dispose();
        }
    }

    private static string FormatSanitizedFailureSummary(
        Exception ex,
        string defaultGenericMessage
    ) =>
        ex switch
        {
            _ when OwaspSpreadsheetSecurityValidator.IsFileParseException(ex) => ex.Message,
            _ when OwaspSpreadsheetSecurityValidator.IsStorageTransportException(ex) =>
                "Temporary file storage outage. Please retry.",
            _ => defaultGenericMessage,
        };

    private static DataTransferActorSnapshot? ResolveWorkerActorSnapshot(DataTransferJob job)
    {
        if (string.IsNullOrWhiteSpace(job.ActorSnapshotJson))
            return null;

        DataTransferActorSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<DataTransferActorSnapshot>(
                job.ActorSnapshotJson,
                JsonOpts
            );
        }
        catch (JsonException)
        {
            return null;
        }

        if (snapshot is null || snapshot.UserId == Guid.Empty)
            return null;

        if (job.TenantId.HasValue)
        {
            if (snapshot.ContextTenantId.HasValue && snapshot.ContextTenantId != job.TenantId)
                return null;

            if (snapshot.ContextTenantId is null)
                snapshot = snapshot with { ContextTenantId = job.TenantId };
        }

        return snapshot;
    }
}
