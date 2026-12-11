using System.Diagnostics;
using System.Text.Json;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Core single-entity and multi-sheet import execution pipeline, terminal job commit,
/// outbox event emission, quota reconciliation, and audit dispatch for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private sealed record DataTransferQuotaLeaseSpec(
        string ResourceType,
        Guid LeaseId,
        int ReservedSlots
    );

    private sealed record DataTransferJobPlanEnvelope(
        IReadOnlyList<DataExchangeSheetMappingInputDto> Sheets,
        IReadOnlyList<DataTransferQuotaLeaseSpec>? QuotaLeases = null
    );

    private sealed class LeaseReconciliationTracker
    {
        public bool Reconciled { get; set; }
    }

    private Task<(
        DataExchangeExecuteImportResponseDto Result,
        IReadOnlyList<DataExchangeGeneratedCredential>? EphemeralCredentials
    )> ExecuteJobCoreAsync(DataTransferJob job, CancellationToken ct) =>
        ExecuteJobCoreAsync(job, leaseTracker: null, ct);

    private async Task<(
        DataExchangeExecuteImportResponseDto Result,
        IReadOnlyList<DataExchangeGeneratedCredential>? EphemeralCredentials
    )> ExecuteJobCoreAsync(
        DataTransferJob job,
        LeaseReconciliationTracker? leaseTracker,
        CancellationToken ct
    )
    {
        var tenantId = job.TenantId ?? Guid.Empty;
        var (sheetSpecs, leaseSpecs) = ParseJobPlanAndLeases(job);

        if (job.Status == DataTransferJobStatus.Cancelled || ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);
            await ReconcileJobLeasesAsync(
                leaseSpecs,
                job,
                state: null,
                useZeroConfirmedCount: true,
                CancellationToken.None
            );
            if (leaseTracker is not null)
                leaseTracker.Reconciled = true;
            return (BuildJobResult(job, 0), null);
        }

        if (
            !await TrySaveJobMutationAsync(
                job,
                j =>
                {
                    j.Status = DataTransferJobStatus.Running;
                    j.StartedAtUtc = DateTime.UtcNow;
                    j.ModifiedAt = DateTime.UtcNow;
                },
                applyOnConcurrentCancel: null,
                ct,
                expectedPreMutationStatus: DataTransferJobStatus.Queued
            )
        )
        {
            // Only release leases if job was concurrently cancelled/failed; never touch an active worker's claim.
            if (job.Status is DataTransferJobStatus.Cancelled or DataTransferJobStatus.Failed)
            {
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: true,
                    CancellationToken.None
                );
                if (leaseTracker is not null)
                    leaseTracker.Reconciled = true;
            }
            return (BuildJobResult(job, 0), null);
        }

        var runCt = _cancellationRegistry is not null
            ? _cancellationRegistry.RegisterJob(job.Id, ct)
            : ct;
        var sw = Stopwatch.StartNew();

        var leasesReconciled = false;
        ImportExecutionAccumulator? state = null;

        try
        {
            await using var sourceStream = await _blobStorage.DownloadAsync(
                BlobContainer,
                job.SourceBlobKey!,
                ct
            );
            if (sourceStream is null)
            {
                await SaveFailedJobSafeAsync(job, "Source upload blob missing or expired.", ct);
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: true,
                    CancellationToken.None
                );
                leasesReconciled = true;
                if (leaseTracker is not null)
                    leaseTracker.Reconciled = true;
                return (BuildJobResult(job, 0), null);
            }

            using var ms = new MemoryStream();
            await sourceStream.CopyToAsync(ms, ct);
            ms.Position = 0;

            if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveCancelledJobSafeAsync(
                    job,
                    "Cancelled by user before processing started.",
                    CancellationToken.None
                );
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: true,
                    CancellationToken.None
                );
                leasesReconciled = true;
                if (leaseTracker is not null)
                    leaseTracker.Reconciled = true;
                return (BuildJobResult(job, 0), null);
            }

            var onboardingMode = Enum.TryParse<DataExchangeIdentityOnboardingMode>(
                job.OnboardingMode,
                true,
                out var om
            )
                ? om
                : DataExchangeIdentityOnboardingMode.StagedPendingInvite;

            if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
            {
                await FailImportGateAsync(
                    job,
                    leaseSpecs,
                    leaseTracker,
                    "Data Transfer feature is disabled for this tenant."
                );
                leasesReconciled = true;
                return (BuildJobResult(job, 0), null);
            }

            if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Import", ct))
            {
                await FailImportGateAsync(
                    job,
                    leaseSpecs,
                    leaseTracker,
                    "Import Studio feature is disabled for this tenant."
                );
                leasesReconciled = true;
                return (BuildJobResult(job, 0), null);
            }

            if (job.IsMultiSheet || sheetSpecs.Count > 1)
            {
                if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.MultiSheetMigration", ct))
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        "Multi-sheet migration feature is disabled for this tenant."
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }

                if (!HasPerm("datatransfer.migrations.execute"))
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        "Actor lacks required permission 'datatransfer.migrations.execute'."
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }
            }

            var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
                StringComparer.OrdinalIgnoreCase
            );
            var providers = new Dictionary<string, IEntityDataExchangeProvider>(
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var spec in sheetSpecs)
            {
                var providerResult = ResolveProviderResult(spec.EntityKey);
                if (providerResult.IsFailure)
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        providerResult.Error.Message
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }

                providers[spec.EntityKey] = providerResult.Value;
                var (desc, _) = await BuildEffectiveDescriptorAsync(
                    tenantId,
                    providerResult.Value,
                    ct
                );

                if (
                    !string.IsNullOrWhiteSpace(desc.RequiredFeatureKey)
                    && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeatureKey, ct)
                )
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        $"Feature '{desc.RequiredFeatureKey}' is disabled for this tenant."
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }

                if (
                    !string.IsNullOrWhiteSpace(desc.ModuleImportFeatureKey)
                    && !await IsFeatureEnabledAsync(tenantId, desc.ModuleImportFeatureKey, ct)
                )
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        $"Module import feature '{desc.ModuleImportFeatureKey}' is disabled for this tenant."
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }

                if (desc.SupportedModes.Count == 0)
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        $"Entity '{desc.EntityKey}' is configured as export-only and does not support import operations."
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }

                // Consistent with admission (DescriptorsAndGates.cs): Upsert requires BOTH Create and Update permissions.
                var hasCreatePerm =
                    string.IsNullOrWhiteSpace(desc.RequiredCreatePermission)
                    || HasPerm(desc.RequiredCreatePermission);
                var hasUpdatePerm =
                    string.IsNullOrWhiteSpace(desc.RequiredUpdatePermission)
                    || HasPerm(desc.RequiredUpdatePermission);

                var hasModePerm = spec.Mode switch
                {
                    DataExchangeImportMode.Insert => hasCreatePerm,
                    DataExchangeImportMode.Update => hasUpdatePerm,
                    _ => hasCreatePerm && hasUpdatePerm,
                };

                if (!HasPerm(desc.RequiredImportPermission) || !hasModePerm)
                {
                    await FailImportGateAsync(
                        job,
                        leaseSpecs,
                        leaseTracker,
                        $"Actor lacks required import permission for '{desc.EntityKey}'."
                    );
                    leasesReconciled = true;
                    return (BuildJobResult(job, 0), null);
                }

                descriptors[spec.EntityKey] = desc;
            }

            var sortResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
                sheetSpecs,
                s => s.EntityKey,
                descriptors,
                s => s.SheetName,
                s => s.Mappings
            );
            if (sortResult.IsFailure)
            {
                await SaveFailedJobSafeAsync(job, sortResult.Error.Message, CancellationToken.None);
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state: null,
                    useZeroConfirmedCount: true,
                    CancellationToken.None
                );
                leasesReconciled = true;
                if (leaseTracker is not null)
                    leaseTracker.Reconciled = true;
                return (BuildJobResult(job, 0), null);
            }

            var orderedSpecs = sortResult.Value;
            state = new ImportExecutionAccumulator();

            using var bulkAudit = BulkAuditScope.Begin();

            foreach (var spec in orderedSpecs)
            {
                if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
                {
                    state.Cancelled = true;
                    break;
                }

                await ExecuteSheetAsync(
                    tenantId,
                    job,
                    spec,
                    providers[spec.EntityKey],
                    descriptors[spec.EntityKey],
                    ms,
                    onboardingMode,
                    state,
                    runCt,
                    ct
                );

                if (state.Cancelled)
                    break;
            }

            string? rejectedBlobKey = job.RejectedBlobKey;
            long rejectedBytes = 0;
            if (state.RejectedSheets.Count > 0)
            {
                using var rejMs = new MemoryStream();
                await _streamEngine.WriteRejectedWorkbookAsync(rejMs, state.RejectedSheets, ct);
                rejectedBytes = rejMs.Length;
                rejMs.Position = 0;
                rejectedBlobKey = $"rejected/{tenantId:N}/{job.Id:N}.xlsx";
                await _blobStorage.UploadAsync(
                    BlobContainer,
                    rejectedBlobKey,
                    rejMs,
                    FormatToContentType(SpreadsheetFormat.Xlsx),
                    ct
                );
            }

            var terminalStatus =
                state.Cancelled ? DataTransferJobStatus.Cancelled
                : state.TotalRejected == 0 ? DataTransferJobStatus.Completed
                : state.TotalCommitted > 0 ? DataTransferJobStatus.CompletedWithErrors
                : DataTransferJobStatus.Failed;

            var terminalSummary =
                state.Cancelled
                    ? $"Job cancelled by user after {state.TotalProcessedRows} processed row(s) ({state.TotalCommitted} committed, {state.TotalCreated} created, {state.TotalUpdated} updated)."
                : state.TotalRejected > 0
                    ? $"{state.TotalCommitted} row(s) committed ({state.TotalCreated} created, {state.TotalUpdated} updated); {state.TotalRejected} row(s) rejected."
                : job.ErrorSummary;

            var finalSaved = await TrySaveJobMutationAsync(
                job,
                j =>
                {
                    j.RejectedBlobKey = rejectedBlobKey;
                    j.TotalRows = Math.Max(j.TotalRows, state.TotalRowsProcessed);
                    j.ProcessedRows = state.TotalProcessedRows;
                    j.CommittedRows = state.TotalCommitted;
                    j.CreatedRows = state.TotalCreated;
                    j.UpdatedRows = state.TotalUpdated;
                    j.RejectedRows = state.TotalRejected;
                    j.CompletedAtUtc ??= DateTime.UtcNow;
                    j.ModifiedAt = DateTime.UtcNow;
                    j.Status = terminalStatus;
                    j.ErrorSummary = terminalSummary;

                    if (
                        terminalStatus
                        is DataTransferJobStatus.Completed
                            or DataTransferJobStatus.CompletedWithErrors
                    )
                    {
                        j.RaiseCompletedEvent();
                    }
                },
                applyOnConcurrentCancel: j =>
                {
                    j.RejectedBlobKey = rejectedBlobKey;
                    j.TotalRows = Math.Max(j.TotalRows, state.TotalRowsProcessed);
                    j.ProcessedRows = state.TotalProcessedRows;
                    j.CommittedRows = state.TotalCommitted;
                    j.CreatedRows = state.TotalCreated;
                    j.UpdatedRows = state.TotalUpdated;
                    j.RejectedRows = state.TotalRejected;
                    j.CompletedAtUtc ??= DateTime.UtcNow;
                    j.ModifiedAt = DateTime.UtcNow;
                    j.ErrorSummary =
                        $"Job cancelled by user after {state.TotalProcessedRows} processed row(s) ({state.TotalCommitted} committed, {state.TotalCreated} created, {state.TotalUpdated} updated).";
                },
                state.Cancelled ? CancellationToken.None : ct,
                expectedPreMutationStatus: DataTransferJobStatus.Running
            );
            if (!finalSaved)
                state.Cancelled = true;

            await ReconcileJobLeasesAsync(
                leaseSpecs,
                job,
                state,
                useZeroConfirmedCount: false,
                CancellationToken.None
            );
            leasesReconciled = true;
            if (leaseTracker is not null)
                leaseTracker.Reconciled = true;

            await _auditService.LogSecurityEventAsync(
                "DATA_EXCHANGE_IMPORT",
                JsonSerializer.Serialize(
                    new
                    {
                        TenantId = tenantId,
                        JobId = job.Id,
                        EntityKey = job.EntityKey,
                        IsMultiSheet = job.IsMultiSheet,
                        TotalRows = state.TotalRowsProcessed,
                        CreatedRows = state.TotalCreated,
                        UpdatedRows = state.TotalUpdated,
                        RejectedRows = state.TotalRejected,
                        OnboardingMode = job.OnboardingMode,
                    }
                ),
                ct
            );

            await SendImportCompletionNotificationAsync(
                tenantId,
                job,
                state,
                descriptors,
                orderedSpecs,
                ct
            );

            sw.Stop();
            _metrics?.RecordExecution(
                kind: job.IsMultiSheet ? "multi_sheet" : "import",
                format: job.FileFormat,
                status: terminalStatus.ToString(),
                durationMs: sw.Elapsed.TotalMilliseconds,
                rowsProcessed: state.TotalProcessedRows,
                artifactBytes: rejectedBytes
            );

            return (
                BuildJobResult(job, state.TotalCascadeDeferred),
                state.AllCredentials.Count > 0 ? state.AllCredentials : null
            );
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);
            if (!leasesReconciled && leaseSpecs.Count > 0)
            {
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state,
                    useZeroConfirmedCount: state is null,
                    CancellationToken.None
                );
                leasesReconciled = true;
                if (leaseTracker is not null)
                    leaseTracker.Reconciled = true;
            }
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "DataTransfer import execution failed for job {JobId}.", job.Id);
            var safeSummary = FormatSanitizedFailureSummary(
                ex,
                "Unexpected processing failure. Quota hold has been released."
            );

            if (state is not null)
            {
                await TrySaveJobMutationAsync(
                    job,
                    j =>
                    {
                        j.TotalRows = Math.Max(j.TotalRows, state.TotalRowsProcessed);
                        j.ProcessedRows = state.TotalProcessedRows;
                        j.CommittedRows = state.TotalCommitted;
                        j.CreatedRows = state.TotalCreated;
                        j.UpdatedRows = state.TotalUpdated;
                        j.RejectedRows = state.TotalRejected;
                        j.CompletedAtUtc ??= DateTime.UtcNow;
                        j.ModifiedAt = DateTime.UtcNow;
                        j.Status = DataTransferJobStatus.Failed;
                        j.ErrorSummary = safeSummary;
                    },
                    applyOnConcurrentCancel: null,
                    CancellationToken.None
                );
            }
            else
            {
                await SaveFailedJobSafeAsync(job, safeSummary, CancellationToken.None);
            }

            if (!leasesReconciled && leaseSpecs.Count > 0)
            {
                await ReconcileJobLeasesAsync(
                    leaseSpecs,
                    job,
                    state,
                    useZeroConfirmedCount: state is null,
                    CancellationToken.None
                );
                leasesReconciled = true;
                if (leaseTracker is not null)
                    leaseTracker.Reconciled = true;
            }

            throw;
        }
        finally
        {
            _cancellationRegistry?.UnregisterJob(job.Id);

            if (!leasesReconciled && leaseSpecs.Count > 0)
            {
                try
                {
                    await ReconcileJobLeasesAsync(
                        leaseSpecs,
                        job,
                        state,
                        useZeroConfirmedCount: false,
                        CancellationToken.None
                    );
                    if (leaseTracker is not null)
                        leaseTracker.Reconciled = true;
                }
                catch
                {
                    // Avoid masking execution failures if lease reconciliation throws transiently during unwinding
                }
            }
        }
    }

    private async Task FailImportGateAsync(
        DataTransferJob job,
        IReadOnlyList<DataTransferQuotaLeaseSpec> leaseSpecs,
        LeaseReconciliationTracker? leaseTracker,
        string reason
    )
    {
        await SaveFailedJobSafeAsync(job, reason, CancellationToken.None);
        await ReconcileJobLeasesAsync(
            leaseSpecs,
            job,
            state: null,
            useZeroConfirmedCount: true,
            CancellationToken.None
        );
        if (leaseTracker is not null)
            leaseTracker.Reconciled = true;
    }

    private static (
        IReadOnlyList<DataExchangeSheetMappingInputDto> Sheets,
        IReadOnlyList<DataTransferQuotaLeaseSpec> Leases
    ) ParseJobPlanAndLeases(DataTransferJob job)
    {
        IReadOnlyList<DataExchangeSheetMappingInputDto> sheets = [];
        var leases = new List<DataTransferQuotaLeaseSpec>();
        var seenLeaseIds = new HashSet<Guid>();

        if (!string.IsNullOrWhiteSpace(job.SheetMappingsJson))
        {
            var trimmed = job.SheetMappingsJson.TrimStart();
            if (trimmed.StartsWith('{'))
            {
                var env = JsonSerializer.Deserialize<DataTransferJobPlanEnvelope>(
                    job.SheetMappingsJson,
                    JsonOpts
                );
                sheets = env?.Sheets ?? [];
                if (env?.QuotaLeases is { Count: > 0 })
                {
                    foreach (var l in env.QuotaLeases)
                    {
                        if (l.LeaseId != Guid.Empty && seenLeaseIds.Add(l.LeaseId))
                            leases.Add(l);
                    }
                }
            }
            else
            {
                sheets = JsonSerializer.Deserialize<List<DataExchangeSheetMappingInputDto>>(
                    job.SheetMappingsJson,
                    JsonOpts
                ) ?? [];
            }
        }

        if (
            job.QuotaLeaseId.HasValue
            && job.QuotaLeaseId.Value != Guid.Empty
            && seenLeaseIds.Add(job.QuotaLeaseId.Value)
        )
        {
            leases.Insert(
                0,
                new DataTransferQuotaLeaseSpec(
                    job.QuotaResourceType ?? string.Empty,
                    job.QuotaLeaseId.Value,
                    job.ReservedQuotaSlots
                )
            );
        }

        return (sheets, leases);
    }

    private async Task ReconcileJobLeasesAsync(
        IReadOnlyList<DataTransferQuotaLeaseSpec> leaseSpecs,
        DataTransferJob job,
        ImportExecutionAccumulator? state,
        bool useZeroConfirmedCount,
        CancellationToken ct
    )
    {
        if (leaseSpecs.Count == 0)
            return;

        var remainingJobCreated = Math.Max(0, job.CreatedRows);

        foreach (var lease in leaseSpecs)
        {
            int confirmed;
            if (useZeroConfirmedCount)
            {
                confirmed = 0;
            }
            else if (state is not null)
            {
                if (
                    !string.IsNullOrWhiteSpace(lease.ResourceType)
                    && state.QuotaResourceCreatedByType.TryGetValue(
                        lease.ResourceType,
                        out var exactCount
                    )
                )
                    confirmed = exactCount;
                else if (
                    string.Equals(
                        lease.ResourceType,
                        job.QuotaResourceType,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    confirmed = state.QuotaResourceCreated;
                else
                    confirmed = 0;
            }
            else if (leaseSpecs.Count == 1)
            {
                confirmed = Math.Max(0, job.CreatedRows);
            }
            else if (remainingJobCreated <= 0)
            {
                confirmed = 0;
            }
            else
            {
                confirmed =
                    lease.ReservedSlots > 0
                        ? Math.Min(lease.ReservedSlots, remainingJobCreated)
                        : remainingJobCreated;
                remainingJobCreated = Math.Max(0, remainingJobCreated - confirmed);
            }

            await _quotaCounter.ReconcileReservationLeaseAsync(lease.LeaseId, confirmed, ct);
        }
    }

    private async Task SendImportCompletionNotificationAsync(
        Guid tenantId,
        DataTransferJob job,
        ImportExecutionAccumulator state,
        Dictionary<string, DataExchangeEntityDescriptor> descriptors,
        IReadOnlyList<DataExchangeSheetMappingInputDto> orderedSpecs,
        CancellationToken ct
    )
    {
        if (
            _notificationService is null
            || (job.IsMultiSheet && state.TotalRowsProcessed <= SyncRowThreshold)
        )
            return;

        try
        {
            string primaryDisplayName;
            if (descriptors.TryGetValue(job.EntityKey, out var primaryDesc))
                primaryDisplayName = primaryDesc.DisplayNameEn;
            else if (TryResolveProvider(job.EntityKey, out var fallbackProvider))
            {
                DataExchangeEntityDescriptor fallbackDesc;
                using (BeginTenantScopedRls("DataExchangeOrchestrator.GetCompletionDisplayName"))
                {
                    fallbackDesc = await fallbackProvider.GetDescriptorAsync(
                        tenantId,
                        CancellationToken.None
                    );
                }
                primaryDisplayName = fallbackDesc.DisplayNameEn;
            }
            else if (
                orderedSpecs.Count > 0
                && descriptors.TryGetValue(orderedSpecs[0].EntityKey, out var firstDesc)
            )
                primaryDisplayName = firstDesc.DisplayNameEn;
            else
                primaryDisplayName = job.EntityKey;

            await _notificationService.SendAsync(
                title: $"Data Exchange {job.Status}: {primaryDisplayName}",
                body: $"Committed {state.TotalCommitted} row(s) ({state.TotalCreated} new, {state.TotalUpdated} updated), rejected {state.TotalRejected} row(s).",
                type: state.Cancelled || state.TotalRejected > 0
                    ? Core.Domain.Enums.NotificationType.Warning
                    : Core.Domain.Enums.NotificationType.Success,
                target: Core.Domain.Enums.NotificationTarget.User,
                userId: _currentUser.Id,
                tenantId: tenantId,
                category: Core.Domain.Enums.NotificationCategory.System,
                actionUrl: "/data-exchange",
                ct: state.Cancelled ? CancellationToken.None : ct
            );
        }
        catch
        {
            // Notification delivery should never abort a completed data import commit
        }
    }
}
