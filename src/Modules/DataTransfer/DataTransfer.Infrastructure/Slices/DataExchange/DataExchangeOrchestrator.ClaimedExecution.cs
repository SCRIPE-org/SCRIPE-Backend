using System.Text.Json;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Claimed job execution wrapper, ambient actor revalidation, and failure sanitization helpers
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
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

        // The queued API requires an operational actor. A retained snapshot without
        // that proof cannot safely select today's provider from a reused entity key.
        if (snapshot is not { IsOperationalUser: true } || snapshot.UserId == Guid.Empty)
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
