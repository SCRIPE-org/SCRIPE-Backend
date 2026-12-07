using System.Text.Json;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Import orchestration entry point performing pre-flight validation, quota lease reservation,
/// job ledger creation, and synchronous or background execution dispatch for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Executes a single-entity or multi-sheet import synchronously (when within sync threshold)
    /// or queues it for immediate background worker execution after reserving required quota slots.
    /// </summary>
    /// <param name="request">Import execution request containing staged upload ID, mode, and mappings.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Import execution result or queued job summary.</returns>
    public async Task<Result<DataExchangeExecuteImportResponseDto>> ExecuteImportAsync(
        DataExchangeExecuteImportRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (
            request.RunInBackground
            && request.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
        )
        {
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation(
                    "DataTransfer.BackgroundNotSupportedForOneTimePassword",
                    "One-time auto-generated passwords must run synchronously and cannot run in background mode."
                )
            );
        }

        var sheetSpecs = NormalizeSheetInputs(
            request.IsMultiSheet,
            request.EntityKey,
            request.Mode,
            request.Mappings,
            request.SheetMappings
        );
        if (sheetSpecs.Count == 0)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation(
                    "DataTransfer.MissingMappings",
                    "Map at least one column before importing."
                )
            );

        foreach (var spec in sheetSpecs)
        {
            var gate = await EnsureImportGateAsync(
                tenantId,
                spec.EntityKey,
                spec.Mode,
                request.IsMultiSheet,
                requireWriteModes: true,
                ct
            );
            if (gate.IsFailure)
                return Result.Failure<DataExchangeExecuteImportResponseDto>(gate.Error);
        }

        // Pre-flight dry run guarantees Hard Quota Block BEFORE any write
        var dryRun = await DryRunAsync(
            new DataExchangeDryRunRequestDto(
                request.UploadId,
                request.Format,
                request.EntityKey,
                request.IsMultiSheet,
                request.Mode,
                request.OnboardingMode,
                request.AllowCreateMissingLookups,
                request.TimeZoneId,
                request.Mappings,
                request.SheetMappings
            ),
            ct
        );
        if (dryRun.IsFailure)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(dryRun.Error);

        if (!dryRun.Value.QuotaPassed)
        {
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation(
                    "DataTransfer.QuotaExceeded",
                    dryRun.Value.QuotaDenialReason
                        ?? "Tenant quota exceeded for requested new records."
                )
            );
        }

        if (
            request.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
            && dryRun.Value.TotalRows > OneTimePasswordSyncLimit
        )
        {
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation(
                    "DataTransfer.OneTimePasswordLimit",
                    $"One-time password generation supports at most {OneTimePasswordSyncLimit} rows synchronously."
                )
            );
        }

        var ext = FormatToExtension(ParseFormat(request.Format));
        var stagingKey = BuildStagingBlobKey(tenantId, request.UploadId, ext);
        var primaryProviderResult = ResolveProviderResult(request.EntityKey);
        if (primaryProviderResult.IsFailure)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                primaryProviderResult.Error
            );

        var (primaryDesc, _) = await BuildEffectiveDescriptorAsync(
            tenantId,
            primaryProviderResult.Value,
            ct
        );
        var sheetDescriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            [request.EntityKey] = primaryDesc,
        };
        foreach (var spec in sheetSpecs)
        {
            if (!sheetDescriptors.ContainsKey(spec.EntityKey))
            {
                var specProviderResult = ResolveProviderResult(spec.EntityKey);
                if (specProviderResult.IsFailure)
                    return Result.Failure<DataExchangeExecuteImportResponseDto>(
                        specProviderResult.Error
                    );

                var (specDesc, _) = await BuildEffectiveDescriptorAsync(
                    tenantId,
                    specProviderResult.Value,
                    ct
                );
                sheetDescriptors[spec.EntityKey] = specDesc;
            }
        }

        var orderedSpecsSort = DataExchangeMappingHelper.TryTopologicalSortSheets(
            sheetSpecs,
            s => s.EntityKey,
            sheetDescriptors,
            s => s.SheetName,
            s => s.Mappings
        );
        if (orderedSpecsSort.IsFailure)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(orderedSpecsSort.Error);

        var resourceRequests = new List<(string ResourceType, int EstimatedNewInserts)>();
        var requestedByResource = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var resourceOrder = new List<string>();

        foreach (var summary in dryRun.Value.SheetSummaries)
        {
            if (
                sheetDescriptors.TryGetValue(summary.EntityKey, out var sDesc)
                && !string.IsNullOrWhiteSpace(sDesc.QuotaResourceType)
            )
            {
                var rt = sDesc.QuotaResourceType.Trim();
                if (!requestedByResource.ContainsKey(rt))
                    resourceOrder.Add(rt);
                requestedByResource[rt] =
                    requestedByResource.GetValueOrDefault(rt) + summary.EstimatedNewInserts;
            }
        }

        if (!string.IsNullOrWhiteSpace(primaryDesc.QuotaResourceType))
        {
            var primaryRt = primaryDesc.QuotaResourceType.Trim();
            if (
                requestedByResource.TryGetValue(primaryRt, out var primaryCount)
                && primaryCount > 0
            )
                resourceRequests.Add((primaryRt, primaryCount));
        }

        foreach (var rt in resourceOrder)
        {
            if (
                !string.Equals(
                    rt,
                    primaryDesc.QuotaResourceType?.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
                && requestedByResource[rt] > 0
            )
            {
                resourceRequests.Add((rt, requestedByResource[rt]));
            }
        }

        var reservedLeases = new List<DataTransferQuotaLeaseSpec>(resourceRequests.Count);
        foreach (var (resourceType, estimatedInserts) in resourceRequests)
        {
            var leaseKey =
                resourceRequests.Count == 1
                    ? $"datatransfer:{request.UploadId:N}"
                    : $"datatransfer:{request.UploadId:N}:{resourceType}";

            var lease = await _quotaCounter.TryReserveSlotsAsync(
                tenantId,
                resourceType,
                estimatedInserts,
                TimeSpan.FromHours(2),
                leaseKey,
                ct
            );
            if (!lease.Allowed)
            {
                foreach (var held in reservedLeases)
                    await _quotaCounter.ReconcileReservationLeaseAsync(
                        held.LeaseId,
                        0,
                        CancellationToken.None
                    );

                return Result.Failure<DataExchangeExecuteImportResponseDto>(
                    Error.Validation(
                        "DataTransfer.QuotaExceeded",
                        lease.DenialReason ?? "Hard quota reservation block prevented import."
                    )
                );
            }

            if (lease.LeaseId.HasValue)
            {
                reservedLeases.Add(
                    new DataTransferQuotaLeaseSpec(
                        resourceType,
                        lease.LeaseId.Value,
                        lease.ReservedCount
                    )
                );
            }
        }

        var targetQuotaResourceType =
            reservedLeases.Count > 0 ? reservedLeases[0].ResourceType
            : !string.IsNullOrWhiteSpace(primaryDesc.QuotaResourceType)
                ? primaryDesc.QuotaResourceType.Trim()
            : sheetSpecs
                .Select(s => sheetDescriptors[s.EntityKey].QuotaResourceType)
                .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r));

        Guid? quotaLeaseId = reservedLeases.Count > 0 ? reservedLeases[0].LeaseId : null;
        var reservedSlots = reservedLeases.Sum(l => l.ReservedSlots);

        var serializedSheetPlan =
            reservedLeases.Count > 1
                ? JsonSerializer.Serialize(
                    new DataTransferJobPlanEnvelope(sheetSpecs, reservedLeases),
                    JsonOpts
                )
                : JsonSerializer.Serialize(sheetSpecs, JsonOpts);

        var actorSnapshot = DataExchangeAmbientContext.Capture(_currentUser);
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = request.IsMultiSheet
                ? DataTransferJobKind.MultiSheetMigration
                : DataTransferJobKind.Import,
            EntityKey = request.EntityKey,
            IsMultiSheet = request.IsMultiSheet,
            ImportMode = request.Mode.ToString(),
            OnboardingMode = request.OnboardingMode.ToString(),
            AllowCreateMissingLookups = request.AllowCreateMissingLookups,
            FileFormat = ext,
            OriginalFileName = request.OriginalFileName,
            Status = DataTransferJobStatus.Queued,
            TotalRows = dryRun.Value.TotalRows,
            ValidRows = dryRun.Value.ValidRows,
            QuotaResourceType = targetQuotaResourceType,
            QuotaLeaseId = quotaLeaseId,
            ReservedQuotaSlots = reservedSlots,
            SourceBlobKey = stagingKey,
            ActorSnapshotJson = actorSnapshot is null
                ? null
                : JsonSerializer.Serialize(actorSnapshot, JsonOpts),
            MappingJson = request.Mappings is null
                ? null
                : JsonSerializer.Serialize(request.Mappings, JsonOpts),
            SheetMappingsJson = serializedSheetPlan,
            TimeZoneId = request.TimeZoneId,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };

        try
        {
            _db.Jobs.Add(job);
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var held in reservedLeases)
                await _quotaCounter.ReconcileReservationLeaseAsync(
                    held.LeaseId,
                    0,
                    CancellationToken.None
                );
            throw;
        }

        // Synchronous path when <= 250 rows (or OneTimeAutoPassword <= 100) AND background mode was not explicitly requested
        if (dryRun.Value.ExecutedSyncEligible && !request.RunInBackground)
        {
            try
            {
                using var rlsScope = BeginDataExchangeScope(
                    "DataExchangeOrchestrator.ExecuteSyncImport"
                );
                var (executedResult, ephemeralCredentials) = await ExecuteJobCoreAsync(job, ct);
                return Result.Success(
                    executedResult with
                    {
                        EphemeralCredentials = ephemeralCredentials,
                    }
                );
            }
            catch (Exception ex) when (OwaspSpreadsheetSecurityValidator.IsFileParseException(ex))
            {
                return Result.Failure<DataExchangeExecuteImportResponseDto>(
                    Error.Validation("DataTransfer.InvalidFile", ex.Message)
                );
            }
            catch (Exception ex)
                when (OwaspSpreadsheetSecurityValidator.IsStorageTransportException(ex))
            {
                return Result.Failure<DataExchangeExecuteImportResponseDto>(
                    Error.ServiceUnavailable(
                        "DataTransfer.StorageUnavailable",
                        "Temporary storage outage while executing import. Please retry."
                    )
                );
            }
        }

        // Asynchronous queued execution: signal immediate worker for <50ms pickup (1-min cron acts as durable safety net)
        _wakeupSignal?.Signal(job.Id);

        return Result.Success(
            new DataExchangeExecuteImportResponseDto(
                JobId: job.Id,
                Status: DataTransferJobStatus.Queued,
                ExecutedSynchronously: false,
                TotalRows: job.TotalRows,
                CommittedRows: 0,
                CreatedRows: 0,
                UpdatedRows: 0,
                RejectedRows: 0,
                CascadeDeferredRows: 0,
                HasRejectedWorkbook: false,
                RejectedDownloadPath: null,
                ErrorSummary: null,
                EphemeralCredentials: null,
                ProcessedRows: 0
            )
        );
    }
}
