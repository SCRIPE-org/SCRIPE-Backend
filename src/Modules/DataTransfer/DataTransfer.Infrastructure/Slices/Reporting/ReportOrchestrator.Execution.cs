using System.Diagnostics;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.Outbox;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Asynchronous background report execution, actor revalidation, heartbeat/cancellation checks,
/// and artifact storage upload for <see cref="ReportOrchestrator"/>.
/// </summary>
public sealed partial class ReportOrchestrator
{
    /// <inheritdoc />
    public async Task<bool> ProcessSingleReportJobAsync(Guid jobId, CancellationToken ct = default)
    {
        DataTransferJob? job;
        using (BeginReportLedgerScope("ReportOrchestrator.ProcessSingleReportJob.Lookup"))
        {
            job = await _db
                .Jobs.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    j =>
                        !j.IsDeleted
                        && j.Id == jobId
                        && j.ImportMode == ReportImportModeMarker
                        && j.Status == DataTransferJobStatus.Queued,
                    ct
                );
        }

        if (job is null)
            return false;

        return await ExecuteClaimedReportJobAsync(job, ct);
    }

    /// <inheritdoc />
    public async Task<int> ProcessPendingReportJobsAsync(CancellationToken ct = default)
    {
        List<DataTransferJob> pendingJobs;
        using (BeginReportLedgerScope("ReportOrchestrator.ProcessPendingReportJobs.Dequeue"))
        {
            pendingJobs = await _db
                .Jobs.IgnoreQueryFilters()
                .Where(j =>
                    !j.IsDeleted
                    && j.ImportMode == ReportImportModeMarker
                    && j.Status == DataTransferJobStatus.Queued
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

            if (await ExecuteClaimedReportJobAsync(job, ct))
                count++;
        }

        return count;
    }

    private async Task<bool> ExecuteClaimedReportJobAsync(DataTransferJob job, CancellationToken ct)
    {
        if (job.Status != DataTransferJobStatus.Queued)
            return false;

        var snapshot = DataTransferSecurityHelper.TryParseActorSnapshot(job.ActorSnapshotJson);
        if (snapshot is null)
        {
            await SaveReportJobFailedAsync(
                job,
                "Queued report job cannot execute without a valid actor security snapshot.",
                CancellationToken.None
            );
            return false;
        }

        var (isAuthorized, effectiveSnapshot, denialReason) =
            await DataTransferSecurityHelper.RevalidateQueuedActorAsync(
                job,
                snapshot,
                _adminInfoResolver,
                _accountRevocationCache,
                _tenantInfoResolver,
                _patAuthenticator,
                _membershipContextResolver,
                _adminPermissionCache,
                _scopeGrantResolver,
                ct
            );

        if (!isAuthorized)
        {
            await SaveReportJobFailedAsync(
                job,
                denialReason
                    ?? "Actor authorization is no longer valid for this queued report job.",
                CancellationToken.None
            );
            return false;
        }

        using var ambientScope = DataExchangeAmbientContext.Begin(effectiveSnapshot);
        await ExecuteReportJobCoreAsync(job, ct);
        return job.Status != DataTransferJobStatus.Cancelled;
    }

    private async Task ExecuteReportJobCoreAsync(DataTransferJob job, CancellationToken ct)
    {
        var tenantId = job.TenantId ?? Guid.Empty;
        if (job.Status == DataTransferJobStatus.Cancelled || ct.IsCancellationRequested)
        {
            await SaveReportJobCancelledAsync(
                job,
                "Report job cancelled by user.",
                CancellationToken.None
            );
            return;
        }

        var request = !string.IsNullOrWhiteSpace(job.MappingJson)
            ? JsonSerializer.Deserialize<GenerateReportRequestDto>(
                job.MappingJson,
                DataTransferSecurityHelper.JsonOpts
            )
            : null;
        request ??= new GenerateReportRequestDto(job.EntityKey);

        var providerResult = ResolveProviderResult(request.ReportKey);
        if (providerResult.IsFailure)
        {
            await SaveReportJobFailedAsync(
                job,
                providerResult.Error.Message,
                CancellationToken.None
            );
            return;
        }

        var provider = providerResult.Value;
        var desc = provider.Descriptor;

        if (
            !await TrySaveReportJobMutationAsync(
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
            if (
                !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", runCt)
                || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", runCt)
                || (
                    !string.IsNullOrWhiteSpace(desc.RequiredFeature)
                    && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeature, runCt)
                )
            )
            {
                await SaveReportJobFailedAsync(
                    job,
                    "Required reporting feature is disabled for this tenant.",
                    CancellationToken.None
                );
                return;
            }

            if (
                (!HasPerm("datatransfer.jobs.manage") && !HasPerm("datatransfer.jobs.view"))
                || !HasPerm(desc.RequiredPermission)
            )
            {
                await SaveReportJobFailedAsync(
                    job,
                    $"Actor lacks required report permission '{desc.RequiredPermission}'.",
                    CancellationToken.None
                );
                return;
            }

            var normalizedLocale = NormalizeLocale(request.Locale);
            var (scopeEn, scopeAr) = DataTransferSecurityHelper.DescribeCallerScope(
                _currentUser,
                desc.RequiredPermission,
                tenantId
            );

            var execContext = new ReportExecutionContext(
                TenantId: tenantId,
                ActorUserId: _currentUser.Id ?? Guid.Empty,
                Locale: normalizedLocale,
                TimeZoneId: request.TimeZoneId,
                FromUtc: request.FromUtc ?? request.DateFrom,
                ToUtc: request.ToUtc ?? request.DateTo,
                Search: request.Search,
                Filters: request.Filters,
                RequestedFormat: request.Format,
                Orientation: request.Orientation ?? desc.DefaultOrientation,
                MaxRows: Math.Max(1, _options.MaxReportRows),
                ScopeSummaryEn: scopeEn,
                ScopeSummaryAr: scopeAr
            );

            Result<ReportDocumentModel> datasetResult;
            // CRITICAL: Explicitly suppress background/DataExchange RLS elevation so provider executes under normal tenant DB-RLS!
            using (BeginTenantScopedRls("ReportOrchestrator.ExecuteQueuedDataset"))
            {
                datasetResult = await provider.BuildDatasetAsync(execContext, runCt);
            }

            if (datasetResult.IsFailure)
            {
                await SaveReportJobFailedAsync(
                    job,
                    datasetResult.Error.Message,
                    CancellationToken.None
                );
                return;
            }

            // Heartbeat + cross-replica cancellation check after dataset query before rendering
            if (await IsReportCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveReportJobCancelledAsync(
                    job,
                    "Report job cancelled by user.",
                    CancellationToken.None
                );
                return;
            }

            var model = datasetResult.Value;
            var totalRows = model.Sections?.Sum(s => s.Rows.Count) ?? 0;

            await TrySaveReportJobMutationAsync(
                job,
                j =>
                {
                    j.TotalRows = totalRows;
                    j.ModifiedAt = DateTime.UtcNow;
                },
                applyOnConcurrentCancel: null,
                runCt,
                expectedPreMutationStatus: DataTransferJobStatus.Running
            );

            var brand = await _brandContextResolver.ResolveAsync(
                tenantId,
                normalizedLocale,
                request.PreferTenantBranding,
                runCt
            );

            var rendered = await _renderEngine.RenderReportAsync(
                model,
                brand,
                request.Format,
                runCt
            );

            if (await IsReportCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveReportJobCancelledAsync(
                    job,
                    "Report job cancelled by user.",
                    CancellationToken.None
                );
                return;
            }

            var ext = FormatToExtension(request.Format);
            var blobKey = $"reports/{tenantId:N}/{job.Id:N}.{ext}";
            await using (var uploadMs = new MemoryStream(rendered.Content, writable: false))
            {
                await _artifactStorage.UploadAsync(
                    BlobContainer,
                    blobKey,
                    uploadMs,
                    rendered.ContentType,
                    ArtifactStorageCategory.Report,
                    CancellationToken.None
                );
            }

            var ttlHours = _options.ReportRetentionHours > 0 ? _options.ReportRetentionHours : 24.0;
            bool saved;
            try
            {
                saved = await TrySaveReportJobMutationAsync(
                    job,
                    j =>
                    {
                        j.ExportBlobKey = blobKey;
                        j.FileFormat = ext;
                        j.OriginalFileName = rendered.FileName;
                        j.TotalRows = totalRows;
                        j.ProcessedRows = totalRows;
                        j.CommittedRows = totalRows;
                        j.Status = DataTransferJobStatus.Completed;
                        j.CompletedAtUtc = DateTime.UtcNow;
                        j.ModifiedAt = DateTime.UtcNow;
                        j.ExpiresAtUtc = DateTime.UtcNow.AddHours(ttlHours);
                        j.RaiseCompletedEvent();
                    },
                    applyOnConcurrentCancel: j =>
                    {
                        j.ErrorSummary ??= "Report job cancelled by user.";
                        j.CompletedAtUtc ??= DateTime.UtcNow;
                        j.ModifiedAt = DateTime.UtcNow;
                    },
                    CancellationToken.None,
                    expectedPreMutationStatus: DataTransferJobStatus.Running
                );
            }
            catch
            {
                await TryDeleteOrphanReportBlobBestEffortAsync(blobKey, job.Id);
                throw;
            }

            if (!saved)
            {
                await TryDeleteOrphanReportBlobBestEffortAsync(blobKey, job.Id);
                return;
            }

            sw.Stop();

            await _auditService.LogSecurityEventAsync(
                "REPORT_GENERATED",
                JsonSerializer.Serialize(
                    new
                    {
                        TenantId = tenantId,
                        JobId = job.Id,
                        ReportKey = desc.ReportKey,
                        Format = ext,
                        Rows = totalRows,
                        Synchronous = false,
                    }
                ),
                CancellationToken.None
            );

            _metrics?.RecordExecution(
                kind: "report",
                format: ext,
                status: "completed",
                durationMs: sw.Elapsed.TotalMilliseconds,
                rowsProcessed: totalRows,
                artifactBytes: rendered.Content.LongLength
            );

            if (_notificationService is not null)
            {
                try
                {
                    await _notificationService.SendAsync(
                        title: $"Report Ready: {desc.TitleEn}",
                        body: $"Generated {desc.TitleEn} ({ext.ToUpperInvariant()}) with {totalRows} row(s).",
                        type: Core.Domain.Enums.NotificationType.Success,
                        target: Core.Domain.Enums.NotificationTarget.User,
                        userId: _currentUser.Id,
                        tenantId: tenantId,
                        category: Core.Domain.Enums.NotificationCategory.System,
                        actionUrl: "/data-exchange/jobs",
                        ct: CancellationToken.None
                    );
                }
                catch
                {
                    // Notification delivery should never fail a completed background report.
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await SaveReportJobCancelledAsync(
                job,
                "Report job cancelled by user.",
                CancellationToken.None
            );
            _metrics?.RecordExecution(
                kind: "report",
                format: job.FileFormat,
                status: "cancelled",
                durationMs: sw.Elapsed.TotalMilliseconds,
                rowsProcessed: job.ProcessedRows
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Report job execution failed for job {JobId}.", job.Id);
            await SaveReportJobFailedAsync(
                job,
                "Report generation failed due to an internal processing error.",
                CancellationToken.None
            );
            _metrics?.RecordExecution(
                kind: "report",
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

    private async Task<bool> IsReportCancellationRequestedAsync(
        Guid jobId,
        CancellationToken runCt,
        CancellationToken hostCt
    )
    {
        if (runCt.IsCancellationRequested || hostCt.IsCancellationRequested)
            return true;

        using (BeginReportLedgerScope("ReportOrchestrator.IsCancellationRequested"))
        {
            var status = await _db
                .Jobs.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(j => !j.IsDeleted && j.Id == jobId)
                .Select(j => j.Status)
                .FirstOrDefaultAsync(hostCt);

            return status == DataTransferJobStatus.Cancelled;
        }
    }

    private async Task<bool> TrySaveReportJobMutationAsync(
        DataTransferJob job,
        Action<DataTransferJob> applyMutation,
        Action<DataTransferJob>? applyOnConcurrentCancel,
        CancellationToken ct,
        DataTransferJobStatus? expectedPreMutationStatus = null
    )
    {
        if (expectedPreMutationStatus.HasValue && job.Status != expectedPreMutationStatus.Value)
            return false;

        applyMutation(job);
        job.AdvanceRowVersion();

        using (BeginReportLedgerScope("ReportOrchestrator.SaveJobMutation"))
        {
            try
            {
                await _db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                DetachPendingOutboxMessages();
                job.ClearDomainEvents();
                await _db.Entry(job).ReloadAsync(CancellationToken.None);

                if (job.Status == DataTransferJobStatus.Cancelled)
                {
                    if (applyOnConcurrentCancel is not null)
                    {
                        applyOnConcurrentCancel(job);
                        job.CompletedAtUtc ??= DateTime.UtcNow;
                        job.AdvanceRowVersion();
                        try
                        {
                            await _db.SaveChangesAsync(CancellationToken.None);
                        }
                        catch (DbUpdateConcurrencyException)
                        {
                            DetachPendingOutboxMessages();
                            job.ClearDomainEvents();
                        }
                    }

                    return false;
                }

                if (
                    expectedPreMutationStatus.HasValue
                    && job.Status != expectedPreMutationStatus.Value
                )
                    return false;

                applyMutation(job);
                job.AdvanceRowVersion();
                try
                {
                    await _db.SaveChangesAsync(ct);
                    return true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    DetachPendingOutboxMessages();
                    job.ClearDomainEvents();
                    return false;
                }
            }
        }
    }

    private void DetachPendingOutboxMessages()
    {
        foreach (
            var entry in _db
                .ChangeTracker.Entries<OutboxMessage>()
                .Where(e => e.State == EntityState.Added)
                .ToList()
        )
        {
            entry.State = EntityState.Detached;
        }
    }

    private Task SaveReportJobCancelledAsync(
        DataTransferJob job,
        string defaultSummary,
        CancellationToken ct
    ) =>
        TrySaveReportJobMutationAsync(
            job,
            j =>
            {
                j.Status = DataTransferJobStatus.Cancelled;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ModifiedAt = DateTime.UtcNow;
                j.ErrorSummary ??= defaultSummary;
            },
            applyOnConcurrentCancel: j =>
            {
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ModifiedAt = DateTime.UtcNow;
                j.ErrorSummary ??= defaultSummary;
            },
            ct
        );

    private Task SaveReportJobFailedAsync(
        DataTransferJob job,
        string errorSummary,
        CancellationToken ct
    ) =>
        TrySaveReportJobMutationAsync(
            job,
            j =>
            {
                j.Status = DataTransferJobStatus.Failed;
                j.ErrorSummary = errorSummary;
                j.CompletedAtUtc = DateTime.UtcNow;
                j.ModifiedAt = DateTime.UtcNow;
            },
            applyOnConcurrentCancel: j =>
            {
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ModifiedAt = DateTime.UtcNow;
            },
            ct
        );

    private async Task TryDeleteOrphanReportBlobBestEffortAsync(string blobKey, Guid jobId)
    {
        try
        {
            await _artifactStorage.DeleteAsync(BlobContainer, blobKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to delete orphaned report blob '{BlobKey}' for cancelled/aborted job {JobId}.",
                blobKey,
                jobId
            );
        }
    }
}
