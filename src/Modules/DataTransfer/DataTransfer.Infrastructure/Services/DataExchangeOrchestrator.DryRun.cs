using Core.Application.Common;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Pre-flight dry-run validation, net-new estimation, and hard quota verification
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Runs pre-flight row, custom field, and tenant quota validation against a staged upload without writing data.
    /// </summary>
    /// <param name="request">Dry-run parameters including staged upload ID and sheet mappings.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Dry-run summary with per-sheet error samples and quota status.</returns>
    public async Task<Result<DataExchangeDryRunResponseDto>> DryRunAsync(
        DataExchangeDryRunRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeDryRunResponseDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        var sheetSpecs = NormalizeSheetInputs(
            request.IsMultiSheet,
            request.EntityKey,
            request.Mode,
            request.Mappings,
            request.SheetMappings
        );
        if (sheetSpecs.Count == 0)
            return Result.Failure<DataExchangeDryRunResponseDto>(Error.Validation("DataTransfer.MissingMappings", "Map at least one column before validating."));

        foreach (var spec in sheetSpecs)
        {
            var gate = await EnsureImportGateAsync(tenantId, spec.EntityKey, spec.Mode, request.IsMultiSheet, requireWriteModes: true, ct);
            if (gate.IsFailure)
                return Result.Failure<DataExchangeDryRunResponseDto>(gate.Error);
        }

        var ext = FormatToExtension(ParseFormat(request.Format));
        var stagingKey = BuildStagingBlobKey(tenantId, request.UploadId, ext);
        await using var sourceStream = await _blobStorage.DownloadAsync(BlobContainer, stagingKey, ct);
        if (sourceStream is null)
            return Result.Failure<DataExchangeDryRunResponseDto>(Error.NotFound("DataTransfer.StagingExpired", "Uploaded session expired or was not found. Re-upload the file."));

        using var ms = new MemoryStream();
        await sourceStream.CopyToAsync(ms, ct);
        ms.Position = 0;

        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase);
        var providers = new Dictionary<string, IEntityDataExchangeProvider>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in sheetSpecs)
        {
            var providerResult = ResolveProviderResult(spec.EntityKey);
            if (providerResult.IsFailure)
                return Result.Failure<DataExchangeDryRunResponseDto>(providerResult.Error);

            providers[spec.EntityKey] = providerResult.Value;
            var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, providerResult.Value, ct);
            descriptors[spec.EntityKey] = desc;
        }

        var orderedSpecs = DataExchangeMappingHelper.TopologicalSortSheets(sheetSpecs, s => s.EntityKey, descriptors);

        var totalRows = 0;
        var validRows = 0;
        var invalidRows = 0;
        var estNew = 0;
        var estUpd = 0;
        var allQuotaPassed = true;
        string? firstDenialReason = null;
        var summaries = new List<DataExchangeDryRunSheetSummaryDto>();
        var sampleErrors = new List<DataExchangeRowValidationError>();

        foreach (var spec in orderedSpecs)
        {
            var (summary, quotaDenial) = await EvaluateDryRunSheetAsync(
                tenantId,
                request,
                spec,
                providers[spec.EntityKey],
                descriptors[spec.EntityKey],
                ms,
                ext,
                sampleErrors,
                ct
            );

            if (!summary.QuotaPassed)
            {
                allQuotaPassed = false;
                firstDenialReason ??= quotaDenial;
            }

            totalRows += summary.TotalRows;
            validRows += summary.ValidRows;
            invalidRows += summary.InvalidRows;
            estNew += summary.EstimatedNewInserts;
            estUpd += summary.EstimatedUpdates;
            summaries.Add(summary);
        }

        if (
            request.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
            && totalRows > OneTimePasswordSyncLimit
        )
        {
            allQuotaPassed = false;
            firstDenialReason ??=
                $"One-time auto-generated passwords are restricted to synchronous imports of <= {OneTimePasswordSyncLimit} rows (file has {totalRows}). Use StagedPendingInvite or ThrottledActivationEmails for larger batches.";
        }

        var syncEligible =
            totalRows <= SyncRowThreshold
            && (request.OnboardingMode != DataExchangeIdentityOnboardingMode.OneTimeAutoPassword || totalRows <= OneTimePasswordSyncLimit);

        return Result.Success(
            new DataExchangeDryRunResponseDto(
                UploadId: request.UploadId,
                CanExecute: validRows > 0 && allQuotaPassed,
                ExecutedSyncEligible: syncEligible,
                TotalRows: totalRows,
                ValidRows: validRows,
                InvalidRows: invalidRows,
                EstimatedNewInserts: estNew,
                EstimatedUpdates: estUpd,
                QuotaPassed: allQuotaPassed,
                QuotaDenialReason: firstDenialReason,
                SheetSummaries: summaries,
                SampleErrors: sampleErrors
            )
        );
    }

    private async Task<(DataExchangeDryRunSheetSummaryDto Summary, string? QuotaDenial)> EvaluateDryRunSheetAsync(
        Guid tenantId,
        DataExchangeDryRunRequestDto request,
        DataExchangeSheetMappingInputDto spec,
        IEntityDataExchangeProvider provider,
        DataExchangeEntityDescriptor desc,
        MemoryStream ms,
        string ext,
        List<DataExchangeRowValidationError> sampleErrors,
        CancellationToken ct
    )
    {
        var colsByKey = desc.Columns.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);
        var permissionResource = ResolvePermissionResource(desc);
        var mappedCfKeys = spec.Mappings
            .Where(m => m.TargetFieldKey.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
            .Select(m => m.TargetFieldKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ms.Position = 0;
        var sTotal = 0;
        var sValid = 0;
        var sInvalid = 0;
        var sheetValidPayloads = new List<DataExchangeRowPayload>();

        await foreach (var row in _streamEngine.ReadRowsAsync(ms, $"staging.{ext}", request.IsMultiSheet ? spec.SheetName : null, ct))
        {
            sTotal++;
            var rowErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                row.SheetName,
                row.RowNumber,
                row.Cells,
                spec.Mappings,
                colsByKey,
                spec.Mode,
                out var normalizedValues
            );

            if (rowErrs.Count > 0)
            {
                sInvalid++;
                if (sampleErrors.Count < 50)
                    sampleErrors.AddRange(rowErrs.Take(50 - sampleErrors.Count));
                continue;
            }

            normalizedValues.TryGetValue("ExternalKey", out var extKey);
            var payload = new DataExchangeRowPayload(
                row.SheetName,
                row.RowNumber,
                extKey,
                normalizedValues,
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            );

            var domainErrs = await provider.ValidateRowAsync(
                payload,
                new DataExchangeExecutionContext(
                    tenantId,
                    _currentUser.Id ?? Guid.Empty,
                    request.UploadId,
                    spec.Mode,
                    spec.Mappings.Select(m => m.TargetFieldKey).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    request.OnboardingMode,
                    request.AllowCreateMissingLookups,
                    request.TimeZoneId,
                    ct
                )
            );

            if (domainErrs.Count > 0)
            {
                sInvalid++;
                if (sampleErrors.Count < 50)
                    sampleErrors.AddRange(domainErrs.Take(50 - sampleErrors.Count));
                continue;
            }

            sValid++;
            sheetValidPayloads.Add(payload);
        }

        if (mappedCfKeys.Count > 0 && sheetValidPayloads.Count > 0)
        {
            var cfItems = sheetValidPayloads.Select(p => new CustomFieldBatchValidationItem(p.RowNumber, p.Values)).ToList();
            var cfErrors = await _customFieldBridge.ValidateBatchAsync(desc.EntityKey, permissionResource, mappedCfKeys, cfItems, ct);
            if (cfErrors.Count > 0)
            {
                var badRows = cfErrors.Select(e => e.RowNumber).ToHashSet();
                sValid = Math.Max(0, sValid - badRows.Count);
                sInvalid += badRows.Count;
                if (sampleErrors.Count < 50)
                    sampleErrors.AddRange(cfErrors.Take(50 - sampleErrors.Count));
            }
        }

        var (sheetNew, sheetUpd) = await EstimateNetNewInsertsAsync(tenantId, desc, spec.Mode, sheetValidPayloads, ct);
        var quota = await GetEffectiveQuotaSnapshotAsync(tenantId, desc, provider, ct);
        var sheetQuotaPassed = true;
        string? sheetDenial = null;
        if (quota.IsEnforced && quota.MaxLimit != -1 && sheetNew > quota.RemainingSlots)
        {
            sheetQuotaPassed = false;
            sheetDenial =
                $"Hard quota block for '{desc.DisplayNameEn}': {sheetNew} net new record(s) required, only {quota.RemainingSlots} of {quota.MaxLimit} slot(s) remaining.";
        }

        return (
            new DataExchangeDryRunSheetSummaryDto(
                SheetName: spec.SheetName,
                EntityKey: spec.EntityKey,
                TotalRows: sTotal,
                ValidRows: sValid,
                InvalidRows: sInvalid,
                EstimatedNewInserts: sheetNew,
                EstimatedUpdates: sheetUpd,
                QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                QuotaRemainingSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                QuotaPassed: sheetQuotaPassed,
                QuotaDenialReason: sheetDenial
            ),
            sheetDenial
        );
    }
}
