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
        chunkPayloads = await FilterInsertExternalKeyConflictsAsync(
            chunkPayloads,
            rawByRowNumber,
            parentRefByRowNumber,
            sheetCtx,
            state,
            hostCt
        );
        if (chunkPayloads.Count == 0)
            return await SaveImportChunkProgressAsync(chunkRowCount, sheetCtx, state, hostCt);

        DataExchangeChunkResult chunkResult;
        using (BeginTenantScopedRls("DataExchangeOrchestrator.ExecuteChunk"))
        {
            chunkResult = await sheetCtx.Provider.ExecuteChunkAsync(
                chunkPayloads,
                sheetCtx.ExecutionContext
            );
        }
        if (
            sheetCtx.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
            && chunkResult.EphemeralCredentials is { Count: > 0 }
        )
        {
            state.AllCredentials.AddRange(chunkResult.EphemeralCredentials);
        }

        var cfPatchInputs = new List<CustomFieldBatchRowInput>();
        var chunkLegacyMaps = new List<StagedLegacyKeyMapCandidate>();
        var pendingCommits = new List<(
            DataExchangeRowOutcome Outcome,
            Guid EntityId,
            string? NaturalKey,
            List<string> SecondaryKeys
        )>(chunkResult.Outcomes.Count);
        var payloadByRow = chunkPayloads.ToDictionary(p => p.RowNumber);
        var chunkRejectedRows = new HashSet<int>();

        foreach (var outcome in chunkResult.Outcomes)
        {
            payloadByRow.TryGetValue(outcome.RowNumber, out var p);
            var nk =
                p is null ? null
                : sheetCtx.NaturalKeyColumns.Count > 1
                    ? BuildCompositeNaturalKey(sheetCtx.NaturalKeyColumns, p)
                : sheetCtx.NaturalKeyColumn is not null
                && p.Values.TryGetValue(sheetCtx.NaturalKeyColumn.Key, out var nkv)
                    ? nkv
                : null;

            if (!outcome.Success || !outcome.EntityId.HasValue)
            {
                chunkRejectedRows.Add(outcome.RowNumber);
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        outcome.RowNumber,
                        outcome.ErrorCode ?? "COMMIT_FAILED",
                        outcome.ErrorColumn ?? "*",
                        outcome.ErrorMessage ?? "Row failed to commit.",
                        parentRefByRowNumber.GetValueOrDefault(outcome.RowNumber),
                        RedactSensitiveRawCells(rawByRowNumber[outcome.RowNumber], sheetCtx)
                    )
                );
                var rejSecKeys = p is not null
                    ? ExtractSecondaryLookupKeys(desc, p.Values, nk)
                    : [];
                RecordFailedKeys(
                    state.FailedKeysByEntity,
                    desc.EntityKey,
                    outcome.ExternalKey ?? p?.ExternalKey,
                    nk,
                    rejSecKeys
                );
                continue;
            }

            var entityId = outcome.EntityId.Value;
            var ext = outcome.ExternalKey ?? p?.ExternalKey;
            var secResolved = p is not null ? ExtractSecondaryLookupKeys(desc, p.Values, nk) : [];
            if (!string.IsNullOrWhiteSpace(ext))
            {
                var cleanExt = ext.Trim();
                chunkLegacyMaps.Add(
                    new StagedLegacyKeyMapCandidate(
                        outcome.RowNumber,
                        nk,
                        secResolved,
                        new ExternalLegacyKeyMap
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sheetCtx.TenantId,
                            EntityKey = desc.EntityKey,
                            ExternalKey = cleanExt,
                            InternalEntityId = entityId,
                            JobId = sheetCtx.Job.Id,
                        }
                    )
                );
            }

            if (sheetCtx.MappedCustomFieldKeys.Count > 0 && p is not null)
                cfPatchInputs.Add(
                    new CustomFieldBatchRowInput(outcome.RowNumber, entityId, p.Values)
                );

            pendingCommits.Add((outcome, entityId, nk, secResolved));
        }

        if (cfPatchInputs.Count > 0)
        {
            var cfErrors = await _customFieldBridge.ApplyBatchPatchAsync(
                desc.EntityKey,
                sheetCtx.PermissionResource,
                sheetCtx.MappedCustomFieldKeys,
                cfPatchInputs,
                hostCt
            );

            if (cfErrors.Count > 0)
            {
                foreach (var grp in cfErrors.GroupBy(e => e.RowNumber))
                {
                    if (!chunkRejectedRows.Add(grp.Key))
                        continue;

                    var firstErr = grp.First();
                    var messages = grp.Select(e => e.ErrorMessage)
                        .Where(m => !string.IsNullOrWhiteSpace(m))
                        .Distinct()
                        .ToList();
                    var combinedMessage =
                        messages.Count > 1
                            ? string.Join("; ", messages)
                            : (firstErr.ErrorMessage ?? "Custom field persistence failed.");

                    var rawCells = rawByRowNumber.TryGetValue(grp.Key, out var foundCells)
                        ? foundCells
                        : new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

                    sheetCtx.SheetRejectedRows.Add(
                        new RejectedWorkbookRow(
                            grp.Key,
                            firstErr.ErrorCode,
                            firstErr.ColumnKey,
                            combinedMessage,
                            parentRefByRowNumber.GetValueOrDefault(grp.Key),
                            RedactSensitiveRawCells(rawCells, sheetCtx)
                        )
                    );

                    payloadByRow.TryGetValue(grp.Key, out var failedPayload);
                    var failedNk =
                        failedPayload is null ? null
                        : sheetCtx.NaturalKeyColumns.Count > 1
                            ? BuildCompositeNaturalKey(sheetCtx.NaturalKeyColumns, failedPayload)
                        : sheetCtx.NaturalKeyColumn is not null
                        && failedPayload.Values.TryGetValue(
                            sheetCtx.NaturalKeyColumn.Key,
                            out var nkv
                        )
                            ? nkv
                        : null;
                    var failedSecs = failedPayload is not null
                        ? ExtractSecondaryLookupKeys(desc, failedPayload.Values, failedNk)
                        : [];
                    RecordFailedKeys(
                        state.FailedKeysByEntity,
                        desc.EntityKey,
                        failedPayload?.ExternalKey,
                        failedNk,
                        failedSecs
                    );
                }
            }
        }

        var eligibleLegacyMaps =
            chunkRejectedRows.Count > 0
                ? chunkLegacyMaps.Where(c => !chunkRejectedRows.Contains(c.RowNumber)).ToList()
                : chunkLegacyMaps;

        if (eligibleLegacyMaps.Count > 0)
        {
            await StageExternalLegacyKeyMapsAsync(
                sheetCtx,
                state,
                eligibleLegacyMaps,
                rawByRowNumber,
                parentRefByRowNumber,
                chunkRejectedRows,
                hostCt
            );
        }

        if (chunkRejectedRows.Count > 0 && sheetCtx.Pass2SelfFkPayloads.Count > 0)
            sheetCtx.Pass2SelfFkPayloads.RemoveAll(x =>
                chunkRejectedRows.Contains(x.Payload.RowNumber)
            );

        foreach (var committed in pendingCommits)
        {
            // Account physically created entity rows toward quota confirmation even if post-commit
            // custom-field patching or legacy-key staging rejected the row afterward.
            if (committed.Outcome.WasCreated)
            {
                if (!string.IsNullOrWhiteSpace(desc.QuotaResourceType))
                {
                    state.QuotaResourceCreatedByType[desc.QuotaResourceType] =
                        state.QuotaResourceCreatedByType.GetValueOrDefault(desc.QuotaResourceType)
                        + 1;
                }

                if (
                    !string.IsNullOrWhiteSpace(sheetCtx.Job.QuotaResourceType)
                    && string.Equals(
                        desc.QuotaResourceType,
                        sheetCtx.Job.QuotaResourceType,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    state.QuotaResourceCreated++;
                }
            }

            if (chunkRejectedRows.Contains(committed.Outcome.RowNumber))
                continue;

            state.TotalCommitted++;
            if (committed.Outcome.WasCreated)
            {
                state.TotalCreated++;
            }
            else
            {
                state.TotalUpdated++;
            }

            if (!string.IsNullOrWhiteSpace(committed.NaturalKey))
                state.SessionResolvedKeys[(desc.EntityKey, committed.NaturalKey.Trim())] =
                    committed.EntityId;
            foreach (var sec in committed.SecondaryKeys)
                state.SessionResolvedKeys.TryAdd((desc.EntityKey, sec), committed.EntityId);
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
            chunkPayloads
                .Select(p => new CustomFieldBatchValidationItem(p.RowNumber, p.Values))
                .ToList(),
            hostCt
        );
        if (cfValidationErrs.Count == 0)
            return chunkPayloads;

        var badMap = cfValidationErrs
            .GroupBy(e => e.RowNumber)
            .ToDictionary(g => g.Key, g => g.First());
        var filtered = new List<DataExchangeRowPayload>(chunkPayloads.Count);
        foreach (var p in chunkPayloads)
        {
            if (badMap.TryGetValue(p.RowNumber, out var cfErr))
            {
                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        p.RowNumber,
                        cfErr.ErrorCode,
                        cfErr.ColumnKey,
                        cfErr.ErrorMessage,
                        null,
                        RedactSensitiveRawCells(rawByRowNumber[p.RowNumber], sheetCtx)
                    )
                );
                var nk =
                    sheetCtx.NaturalKeyColumns.Count > 1
                        ? BuildCompositeNaturalKey(sheetCtx.NaturalKeyColumns, p)
                    : sheetCtx.NaturalKeyColumn is not null
                    && p.Values.TryGetValue(sheetCtx.NaturalKeyColumn.Key, out var nkv)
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

    private static IReadOnlyDictionary<string, string?> RedactSensitiveRawCells(
        IReadOnlyDictionary<string, string?> rawCells,
        ImportSheetExecutionContext sheetCtx
    )
    {
        if (rawCells.Count == 0)
            return rawCells;

        static bool IsSensitiveHeader(string headerKey, ImportSheetExecutionContext ctx) =>
            ctx.SensitiveMappedHeaders.Contains(headerKey)
            || ctx.RestrictedFieldKeys.Contains(headerKey)
            || headerKey.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
            || DataExchangeSecurityPolicy.IsHardDeniedField(headerKey);

        var requiresRedaction = rawCells.Keys.Any(k => IsSensitiveHeader(k, sheetCtx));
        if (!requiresRedaction)
            return rawCells;

        var sanitized = new Dictionary<string, string?>(
            rawCells.Count,
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var (key, val) in rawCells)
        {
            if (IsSensitiveHeader(key, sheetCtx) && !string.IsNullOrWhiteSpace(val))
            {
                sanitized[key] = "[REDACTED]";
            }
            else
            {
                sanitized[key] = val;
            }
        }

        return sanitized;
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
