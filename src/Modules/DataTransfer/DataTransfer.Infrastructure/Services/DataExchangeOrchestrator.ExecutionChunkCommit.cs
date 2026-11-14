using Core.Application.DataExchange;
using DataTransfer.Domain.Entities;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Chunk commit execution, custom-field batch validation/patching, and import progress persistence
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task<bool> CommitImportChunkAsync(
        int chunkRowCount,
        List<DataExchangeRowPayload> chunkPayloads,
        Dictionary<int, IReadOnlyDictionary<string, string?>> rawByRowNumber,
        Dictionary<int, string?> parentRefByRowNumber,
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        CancellationToken hostCt
    )
    {
        var desc = sheetCtx.Descriptor;
        var chunkResult = await sheetCtx.Provider.ExecuteChunkAsync(chunkPayloads, sheetCtx.ExecutionContext);
        if (
            sheetCtx.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
            && chunkResult.EphemeralCredentials is { Count: > 0 }
        )
        {
            state.AllCredentials.AddRange(chunkResult.EphemeralCredentials);
        }

        var cfPatchInputs = new List<CustomFieldBatchRowInput>();
        var payloadByRow = chunkPayloads.ToDictionary(p => p.RowNumber);

        foreach (var outcome in chunkResult.Outcomes)
        {
            payloadByRow.TryGetValue(outcome.RowNumber, out var p);
            var nk = p is not null && sheetCtx.NaturalKeyColumn is not null && p.Values.TryGetValue(sheetCtx.NaturalKeyColumn.Key, out var nkv)
                ? nkv
                : null;

            if (!outcome.Success || !outcome.EntityId.HasValue)
            {
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        outcome.RowNumber,
                        outcome.ErrorCode ?? "COMMIT_FAILED",
                        outcome.ErrorColumn ?? "*",
                        outcome.ErrorMessage ?? "Row failed to commit.",
                        parentRefByRowNumber.GetValueOrDefault(outcome.RowNumber),
                        rawByRowNumber[outcome.RowNumber]
                    )
                );
                var rejSecKeys = p is not null ? ExtractSecondaryLookupKeys(desc, p.Values, nk) : [];
                RecordFailedKeys(state.FailedKeysByEntity, desc.EntityKey, outcome.ExternalKey ?? p?.ExternalKey, nk, rejSecKeys);
                continue;
            }

            state.TotalCommitted++;
            if (outcome.WasCreated)
            {
                state.TotalCreated++;
                if (
                    !string.IsNullOrWhiteSpace(sheetCtx.Job.QuotaResourceType)
                    && string.Equals(desc.QuotaResourceType, sheetCtx.Job.QuotaResourceType, StringComparison.OrdinalIgnoreCase)
                )
                {
                    state.QuotaResourceCreated++;
                }
            }
            else
            {
                state.TotalUpdated++;
            }

            var entityId = outcome.EntityId.Value;
            var ext = outcome.ExternalKey ?? p?.ExternalKey;
            var secResolved = p is not null ? ExtractSecondaryLookupKeys(desc, p.Values, nk) : [];
            if (!string.IsNullOrWhiteSpace(ext))
            {
                var cleanExt = ext.Trim();
                state.SessionResolvedKeys[(desc.EntityKey, cleanExt)] = entityId;
                state.NewLegacyMaps.Add(
                    new ExternalLegacyKeyMap
                    {
                        Id = Guid.NewGuid(),
                        TenantId = sheetCtx.TenantId,
                        EntityKey = desc.EntityKey,
                        ExternalKey = cleanExt,
                        InternalEntityId = entityId,
                        JobId = sheetCtx.Job.Id,
                    }
                );
            }
            if (!string.IsNullOrWhiteSpace(nk))
                state.SessionResolvedKeys[(desc.EntityKey, nk.Trim())] = entityId;
            foreach (var sec in secResolved)
                state.SessionResolvedKeys.TryAdd((desc.EntityKey, sec), entityId);

            if (sheetCtx.MappedCustomFieldKeys.Count > 0 && p is not null)
                cfPatchInputs.Add(new CustomFieldBatchRowInput(outcome.RowNumber, entityId, p.Values));
        }

        if (cfPatchInputs.Count > 0)
        {
            await _customFieldBridge.ApplyBatchPatchAsync(
                desc.EntityKey,
                sheetCtx.PermissionResource,
                sheetCtx.MappedCustomFieldKeys,
                cfPatchInputs,
                hostCt
            );
        }

        return await SaveImportChunkProgressAsync(chunkRowCount, sheetCtx, state, hostCt);
    }

    private async Task<List<DataExchangeRowPayload>> FilterCustomFieldErrorsAsync(
        List<DataExchangeRowPayload> chunkPayloads,
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        Dictionary<int, IReadOnlyDictionary<string, string?>> rawByRowNumber,
        CancellationToken hostCt
    )
    {
        var desc = sheetCtx.Descriptor;
        var cfValidationErrs = await _customFieldBridge.ValidateBatchAsync(
            desc.EntityKey,
            sheetCtx.PermissionResource,
            sheetCtx.MappedCustomFieldKeys,
            chunkPayloads.Select(p => new CustomFieldBatchValidationItem(p.RowNumber, p.Values)).ToList(),
            hostCt
        );
        if (cfValidationErrs.Count == 0)
            return chunkPayloads;

        var badMap = cfValidationErrs.GroupBy(e => e.RowNumber).ToDictionary(g => g.Key, g => g.First());
        var filtered = new List<DataExchangeRowPayload>(chunkPayloads.Count);
        foreach (var p in chunkPayloads)
        {
            if (badMap.TryGetValue(p.RowNumber, out var cfErr))
            {
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(p.RowNumber, cfErr.ErrorCode, cfErr.ColumnKey, cfErr.ErrorMessage, null, rawByRowNumber[p.RowNumber])
                );
                var nk = sheetCtx.NaturalKeyColumn is not null && p.Values.TryGetValue(sheetCtx.NaturalKeyColumn.Key, out var nkv)
                    ? nkv
                    : null;
                var secs = ExtractSecondaryLookupKeys(desc, p.Values, nk);
                RecordFailedKeys(state.FailedKeysByEntity, desc.EntityKey, p.ExternalKey, nk, secs);
            }
            else
            {
                filtered.Add(p);
            }
        }
        return filtered;
    }

    private async Task<bool> SaveImportChunkProgressAsync(
        int chunkLength,
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        CancellationToken hostCt
    )
    {
        state.TotalProcessedRows += chunkLength;
        return await TrySaveChunkProgressAsync(
            sheetCtx.Job,
            state.TotalRowsProcessed,
            state.TotalProcessedRows,
            state.TotalCommitted,
            state.TotalCreated,
            state.TotalUpdated,
            state.TotalRejected + sheetCtx.SheetRejectedRows.Count,
            hostCt
        );
    }
}
