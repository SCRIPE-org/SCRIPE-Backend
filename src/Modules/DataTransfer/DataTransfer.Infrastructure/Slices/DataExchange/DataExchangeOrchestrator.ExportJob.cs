using System.Diagnostics;
using System.Text.Json;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Background export job execution pipeline for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task ExecuteExportJobCoreAsync(DataTransferJob job, CancellationToken ct)
    {
        var tenantId = job.TenantId ?? Guid.Empty;
        if (job.Status == DataTransferJobStatus.Cancelled || ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(
                job,
                "Export job cancelled by user.",
                CancellationToken.None
            );
            return;
        }

        var request = !string.IsNullOrWhiteSpace(job.MappingJson)
            ? JsonSerializer.Deserialize<DataExchangeExportRequestDto>(job.MappingJson, JsonOpts)
            : null;
        request ??= new DataExchangeExportRequestDto(job.EntityKey, job.FileFormat);

        var providerResult = ResolveProviderResult(request.EntityKey);
        if (providerResult.IsFailure)
        {
            await SaveFailedJobSafeAsync(job, providerResult.Error.Message, CancellationToken.None);
            return;
        }

        var provider = providerResult.Value;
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
            return;
        }

        var runCt = _cancellationRegistry is not null
            ? _cancellationRegistry.RegisterJob(job.Id, ct)
            : ct;
        var sw = Stopwatch.StartNew();

        try
        {
            if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", runCt))
            {
                await SaveFailedJobSafeAsync(
                    job,
                    "Data Transfer feature is disabled for this tenant.",
                    CancellationToken.None
                );
                return;
            }

            if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", runCt))
            {
                await SaveFailedJobSafeAsync(
                    job,
                    "Export Studio feature is disabled for this tenant.",
                    CancellationToken.None
                );
                return;
            }

            DataExchangeEntityDescriptor rawDesc;
            using (BeginTenantScopedRls("DataExchangeOrchestrator.GetExportJobDescriptor"))
            {
                rawDesc = await provider.GetDescriptorAsync(tenantId, runCt);
            }
            if (
                !string.IsNullOrWhiteSpace(rawDesc.RequiredFeatureKey)
                && !await IsFeatureEnabledAsync(tenantId, rawDesc.RequiredFeatureKey, runCt)
            )
            {
                await SaveFailedJobSafeAsync(
                    job,
                    $"Feature '{rawDesc.RequiredFeatureKey}' is disabled for this tenant.",
                    CancellationToken.None
                );
                return;
            }

            if (
                !HasPerm(rawDesc.RequiredViewPermission)
                || !HasPerm(rawDesc.RequiredExportPermission)
            )
            {
                await SaveFailedJobSafeAsync(
                    job,
                    $"Actor lacks required view or export permission for '{rawDesc.EntityKey}'.",
                    CancellationToken.None
                );
                return;
            }

            var (effectiveDesc, restrictedFields) = await BuildEffectiveDescriptorAsync(
                tenantId,
                provider,
                runCt
            );
            var fmt = ParseFormat(request.Format);
            var ext = FormatToExtension(fmt);
            var contentType = FormatToContentType(fmt);

            await using var uploadMs = new MemoryStream();
            int rowCount;
            var lastHeartbeatUtc = DateTime.UtcNow;
            var heartbeatInterval = TimeSpan.FromSeconds(
                Math.Clamp(_options.HeartbeatIntervalSeconds, 1, 300)
            );
            using (BeginTenantScopedRls("DataExchangeOrchestrator.WriteExportJobArtifact"))
            {
                rowCount = await WriteExportArtifactAsync(
                    uploadMs,
                    tenantId,
                    provider,
                    effectiveDesc,
                    restrictedFields,
                    request,
                    fmt,
                    runCt,
                    onProgressBatch: async processedCount =>
                    {
                        if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
                        {
                            throw new OperationCanceledException(runCt);
                        }

                        var now = DateTime.UtcNow;
                        if (now - lastHeartbeatUtc >= heartbeatInterval)
                        {
                            lastHeartbeatUtc = now;
                            var progressed = await TrySaveJobMutationAsync(
                                job,
                                j =>
                                {
                                    j.ProcessedRows = processedCount;
                                    j.ModifiedAt = now;
                                },
                                applyOnConcurrentCancel: null,
                                runCt,
                                expectedPreMutationStatus: DataTransferJobStatus.Running
                            );
                            if (!progressed && job.Status == DataTransferJobStatus.Cancelled)
                            {
                                throw new OperationCanceledException(runCt);
                            }
                        }
                    }
                );
            }

            if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveCancelledJobSafeAsync(
                    job,
                    "Export job cancelled by user.",
                    CancellationToken.None
                );
                return;
            }

            var exportBlobKey = $"export/{tenantId:N}/{job.Id:N}.{ext}";
            var artifactBytes = uploadMs.Length;
            uploadMs.Position = 0;
            await _blobStorage.UploadAsync(
                BlobContainer,
                exportBlobKey,
                uploadMs,
                contentType,
                CancellationToken.None
            );

            var ttlHours = _options.ExportRetentionHours > 0 ? _options.ExportRetentionHours : 24.0;
            bool saved;
            try
            {
                saved = await TrySaveJobMutationAsync(
                    job,
                    j =>
                    {
                        j.ExportBlobKey = exportBlobKey;
                        j.FileFormat = ext;
                        j.TotalRows = rowCount;
                        j.ProcessedRows = rowCount;
                        j.CommittedRows = rowCount;
                        j.Status = DataTransferJobStatus.Completed;
                        j.CompletedAtUtc = DateTime.UtcNow;
                        j.ModifiedAt = DateTime.UtcNow;
                        j.ExpiresAtUtc = DateTime.UtcNow.AddHours(ttlHours);
                    },
                    applyOnConcurrentCancel: j =>
                    {
                        j.ErrorSummary ??= "Export job cancelled by user.";
                        j.CompletedAtUtc ??= DateTime.UtcNow;
                        j.ModifiedAt = DateTime.UtcNow;
                    },
                    CancellationToken.None,
                    expectedPreMutationStatus: DataTransferJobStatus.Running
                );
            }
            catch
            {
                await TryDeleteOrphanBlobBestEffortAsync(exportBlobKey, job.Id);
                throw;
            }

            if (!saved)
            {
                await TryDeleteOrphanBlobBestEffortAsync(exportBlobKey, job.Id);
                return;
            }

            sw.Stop();
            await _auditService.LogSecurityEventAsync(
                "DATA_EXCHANGE_EXPORT",
                JsonSerializer.Serialize(
                    new
                    {
                        TenantId = tenantId,
                        JobId = job.Id,
                        EntityKey = effectiveDesc.EntityKey,
                        Format = ext,
                        Rows = rowCount,
                    }
                ),
                CancellationToken.None
            );

            _metrics?.RecordExecution(
                kind: "export",
                format: ext,
                status: "completed",
                durationMs: sw.Elapsed.TotalMilliseconds,
                rowsProcessed: rowCount,
                artifactBytes: artifactBytes
            );

            if (_notificationService is not null)
            {
                try
                {
                    await _notificationService.SendAsync(
                        title: $"Export Ready: {effectiveDesc.DisplayNameEn}",
                        body: $"Exported {rowCount} row(s) to {ext.ToUpperInvariant()} and ready for download.",
                        type: Core.Domain.Enums.NotificationType.Success,
                        target: Core.Domain.Enums.NotificationTarget.User,
                        userId: _currentUser.Id,
                        tenantId: tenantId,
                        category: Core.Domain.Enums.NotificationCategory.System,
                        actionUrl: "/data-exchange",
                        ct: CancellationToken.None
                    );
                }
                catch
                {
                    // Notification delivery should never fail a completed background export
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(
                job,
                "Export job cancelled by user.",
                CancellationToken.None
            );
            _metrics?.RecordExecution(
                kind: "export",
                format: job.FileFormat,
                status: "cancelled",
                durationMs: sw.Elapsed.TotalMilliseconds,
                rowsProcessed: job.ProcessedRows
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "DataTransfer export execution failed for job {JobId}.", job.Id);
            await SaveFailedJobSafeAsync(
                job,
                FormatSanitizedFailureSummary(
                    ex,
                    "Export failed due to an internal processing error."
                ),
                CancellationToken.None
            );
            _metrics?.RecordExecution(
                kind: "export",
                format: job.FileFormat,
                status: "failed",
                durationMs: sw.Elapsed.TotalMilliseconds,
                rowsProcessed: job.ProcessedRows
            );
        }
        finally
        {
            _cancellationRegistry?.UnregisterJob(job.Id);
        }
    }

    private async Task TryDeleteOrphanBlobBestEffortAsync(string blobKey, Guid jobId)
    {
        try
        {
            await _blobStorage.DeleteAsync(BlobContainer, blobKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to delete orphaned export blob '{BlobKey}' for cancelled/aborted job {JobId}.",
                blobKey,
                jobId
            );
        }
    }
}
