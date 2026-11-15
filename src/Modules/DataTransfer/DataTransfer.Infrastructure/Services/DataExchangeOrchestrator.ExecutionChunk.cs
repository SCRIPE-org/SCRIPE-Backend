using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Single-chunk row validation, parent-failure deferral, lookup binding, custom-field batch validation,
/// entity provider persistence, and progress ledger updates for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private sealed record ImportSheetExecutionContext(
        Guid TenantId,
        DataTransferJob Job,
        DataExchangeSheetMappingInputDto Spec,
        IEntityDataExchangeProvider Provider,
        DataExchangeEntityDescriptor Descriptor,
        Dictionary<string, DataExchangeColumnDescriptor> ColumnsByKey,
        string PermissionResource,
        HashSet<string> MappedFieldKeys,
        HashSet<string> MappedCustomFieldKeys,
        HashSet<string> SensitiveMappedHeaders,
        DataExchangeColumnDescriptor? NaturalKeyColumn,
        List<DataExchangeColumnDescriptor> NaturalKeyColumns,
        List<DataExchangeColumnDescriptor> ParentLookupColumns,
        List<DataExchangeColumnDescriptor> SelfFkColumns,
        HashSet<string> InSheetSelfKeys,
        HashSet<string> SeenExternalKeys,
        HashSet<string> SeenNaturalKeys,
        DataExchangeIdentityOnboardingMode OnboardingMode,
        DataExchangeExecutionContext ExecutionContext,
        List<RejectedWorkbookRow> SheetRejectedRows,
        List<(DataExchangeRowPayload Payload, IReadOnlyDictionary<string, string?> RawCells)> Pass2SelfFkPayloads
    );

    private async Task<bool> ProcessImportChunkAsync(
        SpreadsheetRow[] chunkRaw,
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        CancellationToken hostCt
    )
    {
        var desc = sheetCtx.Descriptor;
        var chunkPayloads = new List<DataExchangeRowPayload>();
        var rawByRowNumber = new Dictionary<int, IReadOnlyDictionary<string, string?>>();
        var parentRefByRowNumber = new Dictionary<int, string?>();

        foreach (var row in chunkRaw)
        {
            rawByRowNumber[row.RowNumber] = row.Cells;
            var rowErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                row.SheetName,
                row.RowNumber,
                row.Cells,
                sheetCtx.Spec.Mappings,
                sheetCtx.ColumnsByKey,
                sheetCtx.Spec.Mode,
                out var normalizedValues
            );

            normalizedValues.TryGetValue("ExternalKey", out var extKey);
            var natKey = sheetCtx.NaturalKeyColumn is not null
                && normalizedValues.TryGetValue(sheetCtx.NaturalKeyColumn.Key, out var nv)
                ? nv
                : null;
            var secKeys = ExtractSecondaryLookupKeys(desc, normalizedValues, natKey);

            if (rowErrs.Count > 0)
            {
                var firstErr = rowErrs[0];
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        row.RowNumber,
                        firstErr.ErrorCode,
                        firstErr.ColumnKey,
                        firstErr.ErrorMessage,
                        null,
                        RedactSensitiveRawCells(row.Cells, sheetCtx)
                    )
                );
                RecordFailedKeys(state.FailedKeysByEntity, desc.EntityKey, extKey, natKey, secKeys);
                RecordRawFailedKeyFallbacks(state.FailedKeysByEntity, desc.EntityKey, sheetCtx.NaturalKeyColumn, sheetCtx.Spec.Mappings, row.Cells);
                continue;
            }

            // Multi-sheet topological cascade check: defer child cleanly if parent failed earlier
            string? failedParentRef = null;
            foreach (var pCol in sheetCtx.ParentLookupColumns)
            {
                if (
                    pCol.LookupEntityKey is not null
                    && !string.Equals(pCol.LookupEntityKey, desc.EntityKey, StringComparison.OrdinalIgnoreCase)
                    && normalizedValues.TryGetValue(pCol.Key, out var parentVal)
                    && !string.IsNullOrWhiteSpace(parentVal)
                    && state.FailedKeysByEntity.TryGetValue(pCol.LookupEntityKey, out var failedSet)
                    && failedSet.Contains(parentVal.Trim())
                )
                {
                    failedParentRef = $"{pCol.LookupEntityKey}:{parentVal.Trim()}";
                    break;
                }
            }

            if (failedParentRef is not null)
            {
                state.TotalCascadeDeferred++;
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        row.RowNumber,
                        "PARENT_ROW_FAILED",
                        sheetCtx.ParentLookupColumns[0].Key,
                        $"Deferred because referenced parent ({failedParentRef}) failed validation or commit.",
                        failedParentRef,
                        RedactSensitiveRawCells(row.Cells, sheetCtx)
                    )
                );
                RecordFailedKeys(state.FailedKeysByEntity, desc.EntityKey, extKey, natKey, secKeys);
                continue;
            }

            // Stage 2-pass self-FK columns pointing to an in-sheet parent whose ID is not created yet
            var selfDeferredCols = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var sCol in sheetCtx.SelfFkColumns)
            {
                if (
                    normalizedValues.TryGetValue(sCol.Key, out var selfTargetVal)
                    && !string.IsNullOrWhiteSpace(selfTargetVal)
                    && sheetCtx.InSheetSelfKeys.Contains(selfTargetVal.Trim())
                    && !state.SessionResolvedKeys.ContainsKey((desc.EntityKey, selfTargetVal.Trim()))
                )
                {
                    selfDeferredCols[sCol.Key] = selfTargetVal;
                    normalizedValues.Remove(sCol.Key);
                }
            }

            var payload = new DataExchangeRowPayload(
                row.SheetName,
                row.RowNumber,
                extKey,
                normalizedValues,
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            );

            var domainErrs = await sheetCtx.Provider.ValidateRowAsync(payload, sheetCtx.ExecutionContext);
            if (domainErrs.Count > 0)
            {
                var firstErr = domainErrs[0];
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        row.RowNumber,
                        firstErr.ErrorCode,
                        firstErr.ColumnKey,
                        firstErr.ErrorMessage,
                        null,
                        RedactSensitiveRawCells(row.Cells, sheetCtx)
                    )
                );
                RecordFailedKeys(state.FailedKeysByEntity, desc.EntityKey, extKey, natKey, secKeys);
                continue;
            }

            // Intra-workbook uniqueness check across chunks BEFORE provider batch persistence
            var trimmedExtKey = !string.IsNullOrWhiteSpace(extKey) ? extKey.Trim() : null;
            if (trimmedExtKey is not null && sheetCtx.SeenExternalKeys.Contains(trimmedExtKey))
            {
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        row.RowNumber,
                        "DUPLICATE_EXTERNAL_KEY_IN_WORKBOOK",
                        "ExternalKey",
                        $"Duplicate ExternalKey '{trimmedExtKey}' in worksheet '{sheetCtx.Spec.SheetName}'. Earlier row already claimed this key.",
                        null,
                        RedactSensitiveRawCells(row.Cells, sheetCtx)
                    )
                );
                continue;
            }

            string? compositeNatKey = null;
            if (
                sheetCtx.Spec.Mode is DataExchangeImportMode.Insert or DataExchangeImportMode.Upsert
                && sheetCtx.NaturalKeyColumns.Count > 0
            )
            {
                compositeNatKey = BuildCompositeNaturalKey(sheetCtx.NaturalKeyColumns, normalizedValues);
                if (compositeNatKey is not null && sheetCtx.SeenNaturalKeys.Contains(compositeNatKey))
                {
                    var natColKey = sheetCtx.NaturalKeyColumn?.Key ?? sheetCtx.NaturalKeyColumns[0].Key;
                    sheetCtx.SheetRejectedRows.Add(
                        new RejectedWorkbookRow(
                            row.RowNumber,
                            "DUPLICATE_NATURAL_KEY_IN_WORKBOOK",
                            natColKey,
                            $"Duplicate natural key combination in worksheet '{sheetCtx.Spec.SheetName}'. Earlier row already defines this key.",
                            null,
                            RedactSensitiveRawCells(row.Cells, sheetCtx)
                        )
                    );
                    continue;
                }
            }

            if (trimmedExtKey is not null)
                sheetCtx.SeenExternalKeys.Add(trimmedExtKey);
            if (compositeNatKey is not null)
                sheetCtx.SeenNaturalKeys.Add(compositeNatKey);

            if (selfDeferredCols.Count > 0)
            {
                var restoredValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrWhiteSpace(extKey))
                    restoredValues["ExternalKey"] = extKey;
                if (sheetCtx.NaturalKeyColumn is not null && !string.IsNullOrWhiteSpace(natKey))
                    restoredValues[sheetCtx.NaturalKeyColumn.Key] = natKey;
                foreach (var kv in selfDeferredCols)
                    restoredValues[kv.Key] = kv.Value;

                sheetCtx.Pass2SelfFkPayloads.Add((
                    payload with { Values = restoredValues, ResolvedLookups = new(StringComparer.OrdinalIgnoreCase) },
                    row.Cells
                ));
            }

            chunkPayloads.Add(payload);
        }

        if (chunkPayloads.Count == 0)
        {
            return await SaveImportChunkProgressAsync(chunkRaw.Length, sheetCtx, state, hostCt);
        }

        await ResolveChunkLookupsAsync(sheetCtx.TenantId, desc, chunkPayloads, state.SessionResolvedKeys, hostCt);

        if (sheetCtx.MappedCustomFieldKeys.Count > 0)
        {
            chunkPayloads = await FilterCustomFieldErrorsAsync(chunkPayloads, sheetCtx, state, rawByRowNumber, hostCt);
            if (chunkPayloads.Count == 0)
                return await SaveImportChunkProgressAsync(chunkRaw.Length, sheetCtx, state, hostCt);
        }

        return await CommitImportChunkAsync(
            chunkRaw.Length,
            chunkPayloads,
            rawByRowNumber,
            parentRefByRowNumber,
            sheetCtx,
            state,
            hostCt
        );
    }

    private static string? BuildCompositeNaturalKey(
        IReadOnlyList<DataExchangeColumnDescriptor> naturalKeyColumns,
        IReadOnlyDictionary<string, string?> normalizedValues
    )
    {
        if (naturalKeyColumns.Count == 0)
            return null;

        var parts = new string[naturalKeyColumns.Count];
        var hasNonEmpty = false;
        for (var i = 0; i < naturalKeyColumns.Count; i++)
        {
            var colKey = naturalKeyColumns[i].Key;
            var val = normalizedValues.TryGetValue(colKey, out var raw) && !string.IsNullOrWhiteSpace(raw)
                ? raw.Trim()
                : string.Empty;
            if (val.Length > 0)
                hasNonEmpty = true;

            parts[i] = $"{colKey}={val}";
        }

        return hasNonEmpty ? string.Join('\u001F', parts) : null;
    }
}
