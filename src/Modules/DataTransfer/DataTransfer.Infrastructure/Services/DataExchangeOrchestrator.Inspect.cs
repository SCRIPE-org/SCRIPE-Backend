using System.Text.Json;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Upload inspection, OWASP format parsing, header auto-mapping, and sheet-to-entity matching
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Validates an uploaded spreadsheet, stages it in temporary blob storage, detects sheets,
    /// and suggests column mappings for each worksheet.
    /// </summary>
    /// <param name="entityKey">Primary entity key selected for the upload session.</param>
    /// <param name="fileStream">Uploaded file stream.</param>
    /// <param name="fileName">Original uploaded filename.</param>
    /// <param name="multiSheet">Whether to match all worksheets across registered entities.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Inspection response containing staging upload ID, samples, and mapping suggestions.</returns>
    public async Task<Result<DataExchangeInspectResponseDto>> InspectUploadAsync(
        string entityKey,
        Stream fileStream,
        string fileName,
        bool multiSheet,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeInspectResponseDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        var gateCheck = await EnsureImportGateAsync(
            tenantId,
            entityKey,
            DataExchangeImportMode.Upsert,
            multiSheet,
            requireWriteModes: false,
            ct
        );
        if (gateCheck.IsFailure)
            return Result.Failure<DataExchangeInspectResponseDto>(gateCheck.Error);

        using var buffered = new MemoryStream();
        await fileStream.CopyToAsync(buffered, ct);
        buffered.Position = 0;

        SpreadsheetInspectResult inspected;
        try
        {
            inspected = await _streamEngine.ValidateAndInspectAsync(buffered, fileName, ct);
        }
        catch (Exception ex)
            when (OwaspSpreadsheetSecurityValidator.IsFileParseException(ex) || ex is IOException)
        {
            return Result.Failure<DataExchangeInspectResponseDto>(
                Error.Validation("DataTransfer.InvalidFile", ex.Message)
            );
        }

        if (inspected.Sheets.Count == 0 || inspected.Sheets.All(s => s.IsEmpty))
        {
            return Result.Failure<DataExchangeInspectResponseDto>(
                Error.Validation(
                    "DataTransfer.EmptyFile",
                    "Uploaded spreadsheet contains no data sheets or headers."
                )
            );
        }

        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
            StringComparer.OrdinalIgnoreCase
        );
        if (TryResolveProvider(entityKey, out var primaryProvider))
        {
            var (d, _) = await BuildEffectiveDescriptorAsync(tenantId, primaryProvider, ct);
            descriptors[entityKey] = d;
        }
        if (multiSheet)
        {
            foreach (var p in _providers.Values)
            {
                if (descriptors.ContainsKey(p.EntityKey))
                    continue;

                DataExchangeEntityDescriptor rawDesc;
                using (BeginTenantScopedRls("DataExchangeOrchestrator.InspectMultiSheetDescriptor"))
                {
                    rawDesc = await p.GetDescriptorAsync(tenantId, ct);
                }
                if (
                    !string.IsNullOrWhiteSpace(rawDesc.RequiredFeatureKey)
                    && !await IsFeatureEnabledAsync(tenantId, rawDesc.RequiredFeatureKey, ct)
                )
                {
                    continue;
                }

                if (
                    !string.IsNullOrWhiteSpace(rawDesc.ModuleImportFeatureKey)
                    && !await IsFeatureEnabledAsync(tenantId, rawDesc.ModuleImportFeatureKey, ct)
                )
                {
                    continue;
                }

                if (!HasPerm(rawDesc.RequiredImportPermission))
                    continue;

                var (d, _) = await BuildEffectiveDescriptorAsync(tenantId, p, ct);
                descriptors[p.EntityKey] = d;
            }
        }

        var uploadId = Guid.NewGuid();
        var ext = FormatToExtension(inspected.Format);
        var stagingKey = BuildStagingBlobKey(tenantId, uploadId, ext);
        buffered.Position = 0;
        try
        {
            await _blobStorage.UploadAsync(
                BlobContainer,
                stagingKey,
                buffered,
                FormatToContentType(inspected.Format),
                ct
            );
        }
        catch (Exception ex)
            when (OwaspSpreadsheetSecurityValidator.IsStorageTransportException(ex))
        {
            return Result.Failure<DataExchangeInspectResponseDto>(
                Error.ServiceUnavailable(
                    "DataTransfer.StorageUnavailable",
                    "Temporary blob storage failure while staging the uploaded file. Please retry."
                )
            );
        }

        var defaultPresetsByEntity = await LoadDefaultMappingPresetsByEntityAsync(
            tenantId,
            descriptors.Keys,
            ct
        );

        var inspectedSheets = new List<DataExchangeInspectedSheetDto>(inspected.Sheets.Count);
        foreach (var sheet in inspected.Sheets)
        {
            var matchedEntityKey = ResolveSheetEntityKey(
                sheet.SheetName,
                entityKey,
                descriptors,
                multiSheet
            );
            descriptors.TryGetValue(matchedEntityKey, out var sheetDesc);
            var suggested = sheetDesc is null
                ? []
                : DataExchangeMappingHelper.AutoMapHeaders(sheet.Headers, sheetDesc.Columns);

            defaultPresetsByEntity.TryGetValue(matchedEntityKey, out var defaultPreset);
            var schemaWarnings = BuildSheetSchemaWarnings(
                sheet,
                matchedEntityKey,
                sheetDesc,
                inspected.TemplateSchemaFingerprints,
                defaultPreset
            );

            inspectedSheets.Add(
                new DataExchangeInspectedSheetDto(
                    SheetName: sheet.SheetName,
                    SuggestedEntityKey: matchedEntityKey,
                    Headers: sheet.Headers,
                    SampleRows: sheet.SampleRows,
                    EstimatedRowCount: sheet.EstimatedRowCount,
                    IsEmpty: sheet.IsEmpty,
                    SuggestedMappings: suggested,
                    SchemaWarnings: schemaWarnings.Count > 0 ? schemaWarnings : null
                )
            );
        }

        return Result.Success(
            new DataExchangeInspectResponseDto(
                UploadId: uploadId,
                FileName: Path.GetFileName(fileName),
                Format: ext,
                ByteSize: inspected.ByteSize,
                EntityKey: entityKey,
                IsMultiSheet: multiSheet,
                Sheets: inspectedSheets
            )
        );
    }

    private static string ResolveSheetEntityKey(
        string sheetName,
        string fallbackEntityKey,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor> descriptors,
        bool multiSheet
    )
    {
        if (!multiSheet)
            return fallbackEntityKey;

        var normSheet = DataExchangeMappingHelper.NormalizeToken(sheetName);
        if (string.IsNullOrEmpty(normSheet))
            return fallbackEntityKey;

        var singularSheet = SingularizeNormalizedToken(normSheet);
        var fallbackDot = fallbackEntityKey.IndexOf('.');
        var fallbackModule = fallbackDot > 0 ? fallbackEntityKey[..fallbackDot] : string.Empty;

        static bool SameModule(string key, string modulePrefix) =>
            !string.IsNullOrEmpty(modulePrefix)
            && key.StartsWith(modulePrefix + ".", StringComparison.OrdinalIgnoreCase);

        foreach (var kv in descriptors)
        {
            if (
                DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameEn) == normSheet
                || DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameAr) == normSheet
                || DataExchangeMappingHelper.NormalizeToken(kv.Key) == normSheet
            )
            {
                return kv.Key;
            }
        }

        var leafMatches = descriptors
            .Where(kv =>
            {
                var dot = kv.Key.IndexOf('.');
                var rawLeaf = dot >= 0 ? kv.Key[(dot + 1)..] : kv.Key;
                var normLeaf = DataExchangeMappingHelper.NormalizeToken(rawLeaf);
                return normLeaf == normSheet
                    || SingularizeNormalizedToken(normLeaf) == singularSheet;
            })
            .OrderByDescending(kv => SameModule(kv.Key, fallbackModule))
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (leafMatches.Count > 0)
            return leafMatches[0].Key;

        var containsMatches = descriptors
            .Where(kv =>
            {
                var normEn = DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameEn);
                return !string.IsNullOrEmpty(normEn)
                    && (
                        normSheet.Contains(normEn, StringComparison.Ordinal)
                        || (
                            normSheet.Length >= 3
                            && normEn.Contains(normSheet, StringComparison.Ordinal)
                        )
                    );
            })
            .OrderByDescending(kv => SameModule(kv.Key, fallbackModule))
            .ThenByDescending(kv =>
                DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameEn).Length
            )
            .ToList();

        return containsMatches.Count > 0 ? containsMatches[0].Key : fallbackEntityKey;
    }

    private static string SingularizeNormalizedToken(string token)
    {
        if (token.Length > 4 && token.EndsWith("ies", StringComparison.Ordinal))
            return token[..^3] + "y";
        if (
            token.Length > 4
            && (
                token.EndsWith("ches", StringComparison.Ordinal)
                || token.EndsWith("shes", StringComparison.Ordinal)
                || token.EndsWith("sses", StringComparison.Ordinal)
                || token.EndsWith("xes", StringComparison.Ordinal)
            )
        )
        {
            return token[..^2];
        }
        if (
            token.Length > 3
            && token.EndsWith('s')
            && !token.EndsWith("ss", StringComparison.Ordinal)
        )
            return token[..^1];
        return token;
    }

    private static IReadOnlyList<DataExchangeSheetMappingInputDto> NormalizeSheetInputs(
        bool isMultiSheet,
        string entityKey,
        DataExchangeImportMode mode,
        IReadOnlyList<DataExchangeColumnMapping>? singleMappings,
        IReadOnlyList<DataExchangeSheetMappingInputDto>? multiMappings
    )
    {
        if (multiMappings is { Count: > 0 })
            return multiMappings.Where(s => s.Mappings.Count > 0).ToList();

        if (!isMultiSheet && singleMappings is { Count: > 0 })
            return [new DataExchangeSheetMappingInputDto("Data", entityKey, mode, singleMappings)];

        return [];
    }

    private async Task<
        Dictionary<string, SavedMappingPreset>
    > LoadDefaultMappingPresetsByEntityAsync(
        Guid tenantId,
        IEnumerable<string> entityKeys,
        CancellationToken ct
    )
    {
        var keyList = entityKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var result = new Dictionary<string, SavedMappingPreset>(StringComparer.OrdinalIgnoreCase);
        if (keyList.Count == 0)
            return result;

        var presets = await _db
            .MappingPresets.AsNoTracking()
            .Where(p =>
                !p.IsDeleted
                && p.TenantId == tenantId
                && p.IsDefault
                && keyList.Contains(p.EntityKey)
            )
            .OrderByDescending(p => p.ModifiedAt ?? p.CreatedAt)
            .ToListAsync(ct);

        foreach (var preset in presets)
            result.TryAdd(preset.EntityKey, preset);

        return result;
    }

    private static List<DataExchangeSchemaWarningDto> BuildSheetSchemaWarnings(
        SpreadsheetSheetMetadata sheet,
        string entityKey,
        DataExchangeEntityDescriptor? sheetDesc,
        IReadOnlyDictionary<string, string>? templateSchemaFingerprints,
        SavedMappingPreset? defaultPreset
    )
    {
        var warnings = new List<DataExchangeSchemaWarningDto>();
        if (sheetDesc is null)
            return warnings;

        if (templateSchemaFingerprints is { Count: > 0 })
        {
            string? templateFingerprint = null;
            if (
                !templateSchemaFingerprints.TryGetValue(sheet.SheetName, out templateFingerprint)
                && !string.IsNullOrWhiteSpace(entityKey)
            )
            {
                templateSchemaFingerprints.TryGetValue(entityKey, out templateFingerprint);
            }

            if (!string.IsNullOrWhiteSpace(templateFingerprint))
            {
                var currentFingerprint = SpreadsheetStreamEngine.ComputeSchemaFingerprint(
                    sheetDesc.Columns
                );
                if (
                    !string.Equals(
                        templateFingerprint.Trim(),
                        currentFingerprint,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    warnings.Add(
                        new DataExchangeSchemaWarningDto(
                            Code: "TEMPLATE_FINGERPRINT_DRIFT",
                            EntityKey: entityKey,
                            EntityDisplayNameEn: sheetDesc.DisplayNameEn,
                            EntityDisplayNameAr: sheetDesc.DisplayNameAr,
                            SheetName: sheet.SheetName
                        )
                    );
                }
            }
        }

        if (defaultPreset is not null && !string.IsNullOrWhiteSpace(defaultPreset.MappingJson))
        {
            List<DataExchangeColumnMapping>? presetMappings = null;
            try
            {
                presetMappings = JsonSerializer.Deserialize<List<DataExchangeColumnMapping>>(
                    defaultPreset.MappingJson,
                    JsonOpts
                );
            }
            catch (JsonException)
            {
                warnings.Add(
                    new DataExchangeSchemaWarningDto(
                        Code: "PRESET_INVALID_JSON",
                        PresetName: defaultPreset.Name,
                        SheetName: sheet.SheetName
                    )
                );
            }

            if (presetMappings is { Count: > 0 })
            {
                var colsByKey = sheetDesc.Columns.ToDictionary(
                    c => c.Key,
                    StringComparer.OrdinalIgnoreCase
                );
                var headerSet = sheet
                    .Headers.Where(h => !string.IsNullOrWhiteSpace(h))
                    .Select(h => h.Trim())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var staleTargetFields = presetMappings
                    .Select(m => m.TargetFieldKey?.Trim())
                    .Where(k => !string.IsNullOrWhiteSpace(k))
                    .Select(k => k!)
                    .Where(k =>
                        !colsByKey.TryGetValue(k, out var col)
                        || !col.IsMappable
                        || col.IsAutoGenerated
                        || col.Direction == DataExchangeFieldDirection.ExportOnly
                    )
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (staleTargetFields.Count > 0)
                {
                    warnings.Add(
                        new DataExchangeSchemaWarningDto(
                            Code: "PRESET_STALE_TARGET_FIELDS",
                            PresetName: defaultPreset.Name,
                            SheetName: sheet.SheetName,
                            Items: staleTargetFields
                        )
                    );
                }

                var missingHeaders = presetMappings
                    .Select(m => m.SourceColumnHeader?.Trim())
                    .Where(h => !string.IsNullOrWhiteSpace(h))
                    .Select(h => h!)
                    .Where(h =>
                        !h.StartsWith("@sheet:", StringComparison.OrdinalIgnoreCase)
                        && !headerSet.Contains(h)
                    )
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (missingHeaders.Count > 0)
                {
                    warnings.Add(
                        new DataExchangeSchemaWarningDto(
                            Code: "PRESET_MISSING_HEADERS",
                            PresetName: defaultPreset.Name,
                            SheetName: sheet.SheetName,
                            Items: missingHeaders
                        )
                    );
                }
            }
        }

        return warnings;
    }
}
