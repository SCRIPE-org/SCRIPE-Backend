using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using Microsoft.EntityFrameworkCore;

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
            return Result.Failure<DataExchangeDryRunResponseDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        var sheetSpecs = NormalizeSheetInputs(
            request.IsMultiSheet,
            request.EntityKey,
            request.Mode,
            request.Mappings,
            request.SheetMappings
        );
        if (sheetSpecs.Count == 0)
            return Result.Failure<DataExchangeDryRunResponseDto>(
                Error.Validation(
                    "DataTransfer.MissingMappings",
                    "Map at least one column before validating."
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
                return Result.Failure<DataExchangeDryRunResponseDto>(gate.Error);
        }

        var ext = FormatToExtension(ParseFormat(request.Format));
        var stagingKey = BuildStagingBlobKey(tenantId, request.UploadId, ext);
        using var ms = new MemoryStream();
        try
        {
            var sourceStream = await _blobStorage.DownloadAsync(BlobContainer, stagingKey, ct);
            if (sourceStream is null)
                return Result.Failure<DataExchangeDryRunResponseDto>(
                    Error.NotFound(
                        "DataTransfer.StagingExpired",
                        "Uploaded session expired or was not found. Re-upload the file."
                    )
                );

            await using var ownedSourceStream = sourceStream;
            await ownedSourceStream.CopyToAsync(ms, ct);
            ms.Position = 0;
        }
        catch (Exception ex) when (OwaspSpreadsheetSecurityValidator.IsFileParseException(ex))
        {
            return Result.Failure<DataExchangeDryRunResponseDto>(
                Error.Validation("DataTransfer.InvalidFile", ex.Message)
            );
        }
        catch (Exception ex)
            when (OwaspSpreadsheetSecurityValidator.IsStorageTransportException(ex)
                || ex is IOException
            )
        {
            return Result.Failure<DataExchangeDryRunResponseDto>(
                Error.ServiceUnavailable(
                    "DataTransfer.StorageUnavailable",
                    "Temporary storage outage while loading staged upload. Please retry."
                )
            );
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
                return Result.Failure<DataExchangeDryRunResponseDto>(providerResult.Error);

            providers[spec.EntityKey] = providerResult.Value;
            var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, providerResult.Value, ct);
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
            return Result.Failure<DataExchangeDryRunResponseDto>(sortResult.Error);

        var orderedSpecs = sortResult.Value;

        var totalRows = 0;
        var validRows = 0;
        var invalidRows = 0;
        var estNew = 0;
        var estUpd = 0;
        var allQuotaPassed = true;
        string? firstDenialReason = null;
        var summaries = new List<DataExchangeDryRunSheetSummaryDto>();
        var snapshotsByEntity = new Dictionary<
            string,
            (bool IsEnforced, int Used, int Reserved, int MaxLimit, int RemainingSlots)
        >(StringComparer.OrdinalIgnoreCase);
        var sampleErrors = new List<DataExchangeRowValidationError>();

        var sessionResolvedKeys = new Dictionary<(string EntityKey, string Key), Guid>(
            SessionEntityKeyComparer.Instance
        );

        foreach (var spec in orderedSpecs)
        {
            DataExchangeDryRunSheetSummaryDto summary;
            string? quotaDenial;
            (
                bool IsEnforced,
                int Used,
                int Reserved,
                int MaxLimit,
                int RemainingSlots
            ) quotaSnapshot;
            try
            {
                using var rlsScope = BeginTenantScopedRls("DataExchangeOrchestrator.DryRun");
                (summary, quotaDenial, quotaSnapshot) = await EvaluateDryRunSheetAsync(
                    tenantId,
                    request,
                    spec,
                    providers[spec.EntityKey],
                    descriptors[spec.EntityKey],
                    ms,
                    ext,
                    sessionResolvedKeys,
                    sampleErrors,
                    ct
                );
            }
            catch (Exception ex)
                when (OwaspSpreadsheetSecurityValidator.IsFileParseException(ex)
                    || ex is IOException
                )
            {
                return Result.Failure<DataExchangeDryRunResponseDto>(
                    Error.Validation("DataTransfer.InvalidFile", ex.Message)
                );
            }

            snapshotsByEntity[spec.EntityKey] = quotaSnapshot;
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

        // Pooled multi-sheet quota check: sum net-new inserts across sheets sharing QuotaResourceType or QuotaFeatureKey
        var pooledGroups = Enumerable
            .Range(0, summaries.Count)
            .GroupBy(
                i =>
                    ResolveQuotaPoolKey(
                        descriptors[summaries[i].EntityKey],
                        summaries[i].EntityKey
                    ),
                StringComparer.OrdinalIgnoreCase
            );

        foreach (var group in pooledGroups)
        {
            var indices = group.ToList();
            var poolRequestedNew = indices.Sum(i => summaries[i].EstimatedNewInserts);
            if (poolRequestedNew <= 0)
                continue;

            var enforcedSnaps = indices
                .Select(i => snapshotsByEntity[summaries[i].EntityKey])
                .Where(s => s.IsEnforced && s.MaxLimit >= 0)
                .ToList();

            if (enforcedSnaps.Count == 0)
                continue;

            var poolMaxLimit = enforcedSnaps.Min(s => s.MaxLimit);
            var poolRemaining = enforcedSnaps.Min(s => s.RemainingSlots);
            if (poolMaxLimit != -1 && poolRequestedNew > poolRemaining)
            {
                var firstDesc = descriptors[summaries[indices[0]].EntityKey];
                var poolLabel = !string.IsNullOrWhiteSpace(firstDesc.QuotaResourceType)
                    ? firstDesc.QuotaResourceType!
                    : firstDesc.QuotaFeatureKey ?? firstDesc.DisplayNameEn;

                var poolDenial =
                    indices.Count > 1
                        ? $"Hard quota block for shared resource '{poolLabel}': {poolRequestedNew} combined net new record(s) requested across multiple sheets, only {poolRemaining} of {poolMaxLimit} slot(s) remaining."
                        : $"Hard quota block for '{firstDesc.DisplayNameEn}': {poolRequestedNew} net new record(s) required, only {poolRemaining} of {poolMaxLimit} slot(s) remaining.";

                allQuotaPassed = false;
                firstDenialReason = poolDenial;

                foreach (var idx in indices)
                {
                    summaries[idx] = summaries[idx] with
                    {
                        QuotaPassed = false,
                        QuotaDenialReason =
                            indices.Count > 1
                                ? poolDenial
                                : summaries[idx].QuotaDenialReason ?? poolDenial,
                    };
                }
            }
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
            && (
                request.OnboardingMode != DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
                || totalRows <= OneTimePasswordSyncLimit
            );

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

    private async Task<(
        DataExchangeDryRunSheetSummaryDto Summary,
        string? QuotaDenial,
        (bool IsEnforced, int Used, int Reserved, int MaxLimit, int RemainingSlots) QuotaSnapshot
    )> EvaluateDryRunSheetAsync(
        Guid tenantId,
        DataExchangeDryRunRequestDto request,
        DataExchangeSheetMappingInputDto spec,
        IEntityDataExchangeProvider provider,
        DataExchangeEntityDescriptor desc,
        MemoryStream ms,
        string ext,
        Dictionary<(string EntityKey, string Key), Guid> sessionResolvedKeys,
        List<DataExchangeRowValidationError> sampleErrors,
        CancellationToken ct
    )
    {
        var colsByKey = desc.Columns.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);
        var naturalKeyCols = desc.Columns.Where(c => c.IsNaturalKey).ToList();
        var naturalKeyCol = naturalKeyCols.FirstOrDefault();
        var permissionResource = ResolvePermissionResource(desc);
        var mappedCfKeys = spec
            .Mappings.Where(m =>
                m.TargetFieldKey.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
            )
            .Select(m => m.TargetFieldKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ms.Position = 0;
        var sTotal = 0;
        var sValid = 0;
        var sInvalid = 0;
        var seenExternalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenNaturalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var syntaxValidPayloads = new List<DataExchangeRowPayload>();

        await foreach (
            var row in _streamEngine.ReadRowsAsync(
                ms,
                $"staging.{ext}",
                request.IsMultiSheet ? spec.SheetName : null,
                ct
            )
        )
        {
            sTotal++;
            var rowErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                row.SheetName,
                row.RowNumber,
                row.Cells,
                spec.Mappings,
                colsByKey,
                spec.Mode,
                out var normalizedValues,
                request.TimeZoneId
            );

            if (rowErrs.Count > 0)
            {
                sInvalid++;
                if (sampleErrors.Count < 50)
                    sampleErrors.AddRange(rowErrs.Take(50 - sampleErrors.Count));
                continue;
            }

            normalizedValues.TryGetValue("ExternalKey", out var extKey);
            syntaxValidPayloads.Add(
                new DataExchangeRowPayload(
                    row.SheetName,
                    row.RowNumber,
                    extKey,
                    normalizedValues,
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                )
            );
        }

        // Check existing ExternalKey conflicts in Insert mode against DB & session
        var existingExtKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (spec.Mode == DataExchangeImportMode.Insert && syntaxValidPayloads.Count > 0)
        {
            var extLowerKeys = syntaxValidPayloads
                .Select(ResolveTrimmedExternalKey)
                .Where(k => k is not null)
                .Select(k => k!.ToLowerInvariant())
                .Distinct()
                .ToList();

            if (extLowerKeys.Count > 0)
            {
                var foundExt = await _db
                    .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(m =>
                        !m.IsDeleted
                        && m.TenantId == tenantId
                        && m.EntityKey == desc.EntityKey
                        && extLowerKeys.Contains(m.ExternalKey.ToLower())
                    )
                    .Select(m => m.ExternalKey)
                    .ToListAsync(ct);

                foreach (var k in foundExt)
                {
                    if (!string.IsNullOrWhiteSpace(k))
                        existingExtKeys.Add(k.Trim());
                }
            }
        }

        var execContext = new DataExchangeExecutionContext(
            tenantId,
            _currentUser.Id ?? Guid.Empty,
            request.UploadId,
            spec.Mode,
            spec.Mappings.Select(m => m.TargetFieldKey).ToHashSet(StringComparer.OrdinalIgnoreCase),
            request.OnboardingMode,
            request.AllowCreateMissingLookups,
            request.TimeZoneId,
            ct
        );

        var sheetValidPayloads = new List<DataExchangeRowPayload>();
        foreach (var chunk in syntaxValidPayloads.Chunk(ChunkSize))
        {
            var chunkList = chunk.ToList();
            await ResolveChunkLookupsAsync(
                tenantId,
                desc,
                chunkList,
                sessionResolvedKeys,
                ct,
                spec.Mode
            );

            foreach (var payload in chunkList)
            {
                var cleanExt = ResolveTrimmedExternalKey(payload);
                if (cleanExt is not null)
                {
                    if (
                        spec.Mode == DataExchangeImportMode.Insert
                        && existingExtKeys.Contains(cleanExt)
                    )
                    {
                        sInvalid++;
                        if (sampleErrors.Count < 50)
                        {
                            sampleErrors.Add(
                                new DataExchangeRowValidationError(
                                    payload.RowNumber,
                                    spec.SheetName,
                                    "ExternalKey",
                                    "EXTERNAL_KEY_CONFLICT",
                                    $"External key '{cleanExt}' is already mapped and cannot be reassigned in Insert mode."
                                )
                            );
                        }
                        continue;
                    }

                    if (!seenExternalKeys.Add(cleanExt))
                    {
                        sInvalid++;
                        if (sampleErrors.Count < 50)
                        {
                            sampleErrors.Add(
                                new DataExchangeRowValidationError(
                                    payload.RowNumber,
                                    spec.SheetName,
                                    "ExternalKey",
                                    "DUPLICATE_EXTERNAL_KEY_IN_WORKBOOK",
                                    $"Duplicate ExternalKey '{cleanExt}' in worksheet '{spec.SheetName}'."
                                )
                            );
                        }
                        continue;
                    }
                }

                if (
                    spec.Mode is DataExchangeImportMode.Insert or DataExchangeImportMode.Upsert
                    && naturalKeyCols.Count > 0
                )
                {
                    var compositeNatKey = BuildCompositeNaturalKey(naturalKeyCols, payload);
                    if (compositeNatKey is not null && !seenNaturalKeys.Add(compositeNatKey))
                    {
                        sInvalid++;
                        if (sampleErrors.Count < 50)
                        {
                            sampleErrors.Add(
                                new DataExchangeRowValidationError(
                                    payload.RowNumber,
                                    spec.SheetName,
                                    naturalKeyCol?.Key ?? naturalKeyCols[0].Key,
                                    "DUPLICATE_NATURAL_KEY_IN_WORKBOOK",
                                    $"Duplicate natural key combination in worksheet '{spec.SheetName}'."
                                )
                            );
                        }
                        continue;
                    }
                }

                IReadOnlyList<DataExchangeRowValidationError> domainErrs;
                using (BeginTenantScopedRls("DataExchangeOrchestrator.ValidateRow"))
                {
                    domainErrs = await provider.ValidateRowAsync(payload, execContext);
                }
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
        }

        if (mappedCfKeys.Count > 0 && sheetValidPayloads.Count > 0)
        {
            var cfItems = sheetValidPayloads
                .Select(p => new CustomFieldBatchValidationItem(p.RowNumber, p.Values))
                .ToList();
            var cfErrors = await _customFieldBridge.ValidateBatchAsync(
                desc.EntityKey,
                permissionResource,
                mappedCfKeys,
                cfItems,
                ct
            );
            if (cfErrors.Count > 0)
            {
                var badRows = cfErrors.Select(e => e.RowNumber).ToHashSet();
                sValid = Math.Max(0, sValid - badRows.Count);
                sInvalid += badRows.Count;
                if (sampleErrors.Count < 50)
                    sampleErrors.AddRange(cfErrors.Take(50 - sampleErrors.Count));
            }
        }

        var (sheetNew, sheetUpd) = await EstimateNetNewInsertsAsync(
            tenantId,
            desc,
            spec.Mode,
            sheetValidPayloads,
            ct
        );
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
            sheetDenial,
            quota
        );
    }

    private static string ResolveQuotaPoolKey(
        DataExchangeEntityDescriptor desc,
        string fallbackEntityKey
    )
    {
        if (!string.IsNullOrWhiteSpace(desc.QuotaResourceType))
            return $"res:{desc.QuotaResourceType.Trim().ToLowerInvariant()}";
        if (!string.IsNullOrWhiteSpace(desc.QuotaFeatureKey))
            return $"feat:{desc.QuotaFeatureKey.Trim().ToLowerInvariant()}";
        return $"ent:{fallbackEntityKey.Trim().ToLowerInvariant()}";
    }
}
