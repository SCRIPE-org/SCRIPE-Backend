using System.Diagnostics;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Synchronous and asynchronous formula-safe entity export orchestration
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Executes a synchronous formula-safe export for the requested entity and columns,
    /// recording an export ledger entry and security audit log.
    /// </summary>
    /// <param name="request">Export filter, format, column selection, and locale parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Binary export file or validation/not-found/forbidden failure result.</returns>
    public async Task<Result<DataExchangeBinaryFile>> ExecuteExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        var providerResult = ResolveProviderResult(request.EntityKey);
        if (providerResult.IsFailure)
            return Result.Failure<DataExchangeBinaryFile>(providerResult.Error);

        var provider = providerResult.Value;
        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
        )
        {
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange Export is not enabled for this edition."
                )
            );
        }

        var (effectiveDesc, restrictedFields) = await BuildEffectiveDescriptorAsync(
            tenantId,
            provider,
            ct
        );

        if (
            !string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
            && !await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
        )
        {
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden(
                    "FeatureDisabled",
                    $"Feature '{effectiveDesc.RequiredFeatureKey}' is not enabled for this tenant."
                )
            );
        }

        if (
            !HasPerm(effectiveDesc.RequiredExportPermission)
            || !HasPerm(effectiveDesc.RequiredViewPermission)
        )
        {
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Export requires both the entity export and view permissions."
                )
            );
        }

        var fmt = ParseFormat(request.Format);
        var ext = FormatToExtension(fmt);
        var contentType = FormatToContentType(fmt);
        var sw = Stopwatch.StartNew();
        using var ms = new MemoryStream();
        int rowCount;
        using (BeginTenantScopedRls("DataExchangeOrchestrator.ExecuteSyncExport"))
        {
            rowCount = await WriteExportArtifactAsync(
                ms,
                tenantId,
                provider,
                effectiveDesc,
                restrictedFields,
                request,
                fmt,
                ct
            );
        }
        var artifactBytes = ms.ToArray();
        sw.Stop();

        var retentionHours =
            _options.ExportRetentionHours > 0 ? _options.ExportRetentionHours : 24.0;
        var actorSnapshot = DataExchangeAmbientContext.Capture(_currentUser);
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = effectiveDesc.EntityKey,
            FileFormat = ext,
            OriginalFileName = $"{effectiveDesc.EntityKey.Replace('.', '-')}-export.{ext}",
            Status = DataTransferJobStatus.Completed,
            TotalRows = rowCount,
            ProcessedRows = rowCount,
            CommittedRows = rowCount,
            ActorSnapshotJson = actorSnapshot is not null
                ? JsonSerializer.Serialize(actorSnapshot, JsonOpts)
                : null,
            StartedAtUtc = DateTime.UtcNow,
            CompletedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(retentionHours),
        };
        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_EXPORT",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    EntityKey = effectiveDesc.EntityKey,
                    Format = ext,
                    Rows = rowCount,
                }
            ),
            ct
        );

        _metrics?.RecordExecution(
            kind: "export",
            format: ext,
            status: "sync",
            durationMs: sw.Elapsed.TotalMilliseconds,
            rowsProcessed: rowCount,
            artifactBytes: artifactBytes.LongLength
        );

        return Result.Success(
            new DataExchangeBinaryFile(
                artifactBytes,
                contentType,
                $"{effectiveDesc.EntityKey.Replace('.', '-')}-export.{ext}"
            )
        );
    }

    /// <summary>
    /// Enqueues an asynchronous background export job and signals the immediate background worker.
    /// </summary>
    /// <param name="request">Export filter, format, column selection, and locale parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Queued job metadata DTO or validation/not-found/forbidden failure result.</returns>
    public async Task<Result<DataTransferJobDto>> EnqueueExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataTransferJobDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        var providerResult = ResolveProviderResult(request.EntityKey);
        if (providerResult.IsFailure)
            return Result.Failure<DataTransferJobDto>(providerResult.Error);

        var provider = providerResult.Value;
        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
        )
        {
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange Export is not enabled for this edition."
                )
            );
        }

        var (effectiveDesc, _) = await BuildEffectiveDescriptorAsync(tenantId, provider, ct);

        if (
            !string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
            && !await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
        )
        {
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden(
                    "FeatureDisabled",
                    $"Feature '{effectiveDesc.RequiredFeatureKey}' is not enabled for this tenant."
                )
            );
        }

        if (
            !HasPerm(effectiveDesc.RequiredExportPermission)
            || !HasPerm(effectiveDesc.RequiredViewPermission)
        )
        {
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Export requires both the entity export and view permissions."
                )
            );
        }

        var fmt = ParseFormat(request.Format);
        var ext = FormatToExtension(fmt);
        var canonicalRequest = request with { EntityKey = effectiveDesc.EntityKey };
        var actorSnapshot = DataExchangeAmbientContext.Capture(_currentUser);

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = effectiveDesc.EntityKey,
            FileFormat = ext,
            OriginalFileName = $"{effectiveDesc.EntityKey.Replace('.', '-')}-export.{ext}",
            Status = DataTransferJobStatus.Queued,
            TotalRows = 0,
            ProcessedRows = 0,
            CommittedRows = 0,
            ActorSnapshotJson = actorSnapshot is null
                ? null
                : JsonSerializer.Serialize(actorSnapshot, JsonOpts),
            MappingJson = JsonSerializer.Serialize(canonicalRequest, JsonOpts),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(
                _options.ExportRetentionHours > 0 ? _options.ExportRetentionHours : 24.0
            ),
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        _wakeupSignal?.Signal(job.Id, tenantId);

        return Result.Success(MapJob(job));
    }
}
