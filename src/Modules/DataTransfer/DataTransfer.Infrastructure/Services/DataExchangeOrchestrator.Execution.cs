using System.Text.Json;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Core single-entity and multi-sheet import execution pipeline, terminal job commit,
/// outbox event emission, quota reconciliation, and audit dispatch for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task<(
        DataExchangeExecuteImportResponseDto Result,
        IReadOnlyList<DataExchangeGeneratedCredential>? EphemeralCredentials
    )> ExecuteJobCoreAsync(DataTransferJob job, CancellationToken ct)
    {
        var tenantId = job.TenantId ?? Guid.Empty;
        if (job.Status == DataTransferJobStatus.Cancelled || ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);
            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
            return (BuildJobResult(job, 0), null);
        }

        if (
            !await TrySaveJobMutationAsync(
                job,
                j =>
                {
                    j.Status = DataTransferJobStatus.Running;
                    j.StartedAtUtc = DateTime.UtcNow;
                },
                applyOnConcurrentCancel: null,
                ct
            )
        )
        {
            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
            return (BuildJobResult(job, 0), null);
        }

        var runCt = _cancellationRegistry is not null
            ? _cancellationRegistry.RegisterJob(job.Id, ct)
            : ct;

        try
        {
            await using var sourceStream = await _blobStorage.DownloadAsync(BlobContainer, job.SourceBlobKey!, ct);
            if (sourceStream is null)
            {
                await SaveFailedJobSafeAsync(job, "Source upload blob missing or expired.", ct);
                if (job.QuotaLeaseId.HasValue)
                    await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, ct);
                return (BuildJobResult(job, 0), null);
            }

            using var ms = new MemoryStream();
            await sourceStream.CopyToAsync(ms, ct);
            ms.Position = 0;

            if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveCancelledJobSafeAsync(job, "Cancelled by user before processing started.", CancellationToken.None);
                if (job.QuotaLeaseId.HasValue)
                    await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
                return (BuildJobResult(job, 0), null);
            }

            var sheetSpecs = !string.IsNullOrWhiteSpace(job.SheetMappingsJson)
                ? JsonSerializer.Deserialize<List<DataExchangeSheetMappingInputDto>>(job.SheetMappingsJson, JsonOpts) ?? []
                : [];

            var onboardingMode = Enum.TryParse<DataExchangeIdentityOnboardingMode>(job.OnboardingMode, true, out var om)
                ? om
                : DataExchangeIdentityOnboardingMode.StagedPendingInvite;

            var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase);
            var providers = new Dictionary<string, IEntityDataExchangeProvider>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in sheetSpecs)
            {
                var providerResult = ResolveProviderResult(spec.EntityKey);
                if (providerResult.IsFailure)
                {
                    await SaveFailedJobSafeAsync(job, providerResult.Error.Message, CancellationToken.None);
                    if (job.QuotaLeaseId.HasValue)
                        await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
                    return (BuildJobResult(job, 0), null);
                }

                providers[spec.EntityKey] = providerResult.Value;
                var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, providerResult.Value, ct);
                descriptors[spec.EntityKey] = desc;
            }

            var orderedSpecs = DataExchangeMappingHelper.TopologicalSortSheets(sheetSpecs, s => s.EntityKey, descriptors);
            var state = new ImportExecutionAccumulator();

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

            // Persist newly learned ExternalLegacyKeyMaps (idempotent upsert per tenant+entity+extKey)
            if (state.NewLegacyMaps.Count > 0)
            {
                await PersistExternalLegacyKeyMapsAsync(tenantId, state.NewLegacyMaps, ct);
            }

            string? rejectedBlobKey = job.RejectedBlobKey;
            if (state.RejectedSheets.Count > 0)
            {
                using var rejMs = new MemoryStream();
                await _streamEngine.WriteRejectedWorkbookAsync(rejMs, state.RejectedSheets, ct);
                rejMs.Position = 0;
                rejectedBlobKey = $"rejected/{tenantId:N}/{job.Id:N}.xlsx";
                await _blobStorage.UploadAsync(BlobContainer, rejectedBlobKey, rejMs, FormatToContentType(SpreadsheetFormat.Xlsx), ct);
            }

            var terminalStatus = state.Cancelled
                ? DataTransferJobStatus.Cancelled
                : state.TotalRejected == 0
                    ? DataTransferJobStatus.Completed
                    : state.TotalCommitted > 0
                        ? DataTransferJobStatus.CompletedWithErrors
                        : DataTransferJobStatus.Failed;

            var terminalSummary = state.Cancelled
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
                    j.Status = terminalStatus;
                    j.ErrorSummary = terminalSummary;

                    if (terminalStatus is DataTransferJobStatus.Completed or DataTransferJobStatus.CompletedWithErrors)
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
                    j.ErrorSummary =
                        $"Job cancelled by user after {state.TotalProcessedRows} processed row(s) ({state.TotalCommitted} committed, {state.TotalCreated} created, {state.TotalUpdated} updated).";
                },
                state.Cancelled ? CancellationToken.None : ct
            );
            if (!finalSaved)
                state.Cancelled = true;

            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, state.QuotaResourceCreated, ct);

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

            await SendImportCompletionNotificationAsync(tenantId, job, state, descriptors, orderedSpecs, ct);

            return (
                BuildJobResult(job, state.TotalCascadeDeferred),
                state.AllCredentials.Count > 0 ? state.AllCredentials : null
            );
        }
        finally
        {
            _cancellationRegistry?.UnregisterJob(job.Id);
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
        if (_notificationService is null || (job.IsMultiSheet && state.TotalRowsProcessed <= SyncRowThreshold))
            return;

        try
        {
            string primaryDisplayName;
            if (descriptors.TryGetValue(job.EntityKey, out var primaryDesc))
                primaryDisplayName = primaryDesc.DisplayNameEn;
            else if (TryResolveProvider(job.EntityKey, out var fallbackProvider))
            {
                var fallbackDesc = await fallbackProvider.GetDescriptorAsync(tenantId, CancellationToken.None);
                primaryDisplayName = fallbackDesc.DisplayNameEn;
            }
            else if (orderedSpecs.Count > 0 && descriptors.TryGetValue(orderedSpecs[0].EntityKey, out var firstDesc))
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
                actionUrl: "/admin/data-exchange",
                ct: state.Cancelled ? CancellationToken.None : ct
            );
        }
        catch
        {
            // Notification delivery should never abort a completed data import commit
        }
    }
}
