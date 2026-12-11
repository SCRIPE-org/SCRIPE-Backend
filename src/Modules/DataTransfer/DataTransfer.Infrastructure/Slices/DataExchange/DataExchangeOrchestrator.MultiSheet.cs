using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Cross-module natural-key &amp; legacy external-key lookup batch resolution, legacy map persistence,
/// and parent-child cascade key tracking for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task ResolveChunkLookupsAsync(
        Guid tenantId,
        DataExchangeEntityDescriptor desc,
        IReadOnlyList<DataExchangeRowPayload> payloads,
        Dictionary<(string EntityKey, string Key), Guid> sessionResolvedKeys,
        CancellationToken ct,
        DataExchangeImportMode mode = DataExchangeImportMode.Insert
    )
    {
        if (payloads.Count == 0)
            return;

        if (mode != DataExchangeImportMode.Insert)
        {
            await ResolveExternalKeysForUpdateAsync(
                tenantId,
                desc.EntityKey,
                payloads,
                sessionResolvedKeys,
                ct
            );
        }

        var lookupCols = desc
            .Columns.Where(c =>
                c.DataType == DataExchangeColumnType.Lookup
                && !string.IsNullOrWhiteSpace(c.LookupEntityKey)
            )
            .ToList();

        foreach (var col in lookupCols)
        {
            var targetKeys = SplitLookupEntityKeys(col.LookupEntityKey);
            if (targetKeys.Length == 0)
                continue;

            var unresolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in payloads)
            {
                if (
                    !p.Values.TryGetValue(col.Key, out var rawLookup)
                    || string.IsNullOrWhiteSpace(rawLookup)
                )
                    continue;

                var trimmedLookup = rawLookup.Trim();
                var resolvedInSession = false;
                foreach (var targetKey in targetKeys)
                {
                    if (sessionResolvedKeys.TryGetValue((targetKey, trimmedLookup), out var hit))
                    {
                        p.ResolvedLookups[col.Key] = hit;
                        resolvedInSession = true;
                        break;
                    }
                }

                if (!resolvedInSession)
                    unresolved.Add(trimmedLookup);
            }

            if (unresolved.Count == 0)
                continue;

            // Check persistent ExternalLegacyKeyMaps first (case-insensitive across SQL Server, PostgreSQL, Oracle, and InMemory)
            var unresolvedLower = unresolved.Select(k => k.ToLowerInvariant()).Distinct().ToList();
            var targetKeySet = targetKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var extRows = await _db
                .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(m =>
                    !m.IsDeleted
                    && m.TenantId == tenantId
                    && targetKeySet.Contains(m.EntityKey)
                    && unresolvedLower.Contains(m.ExternalKey.ToLower())
                )
                .Select(m => new
                {
                    m.EntityKey,
                    m.ExternalKey,
                    m.InternalEntityId,
                })
                .ToListAsync(ct);

            var extHits = new Dictionary<(string TargetKey, string Key), Guid>(
                SessionEntityKeyComparer.Instance
            );
            foreach (var m in extRows)
            {
                if (!string.IsNullOrWhiteSpace(m.ExternalKey))
                    extHits.TryAdd((m.EntityKey, m.ExternalKey.Trim()), m.InternalEntityId);
            }

            // Resolve remaining keys through IEntityLookupRegistry in <= 200-key sub-batches across split target keys
            var remainingForRegistry = unresolved
                .Where(k => !targetKeys.Any(tk => extHits.ContainsKey((tk, k))))
                .ToList();
            var regHits = new Dictionary<(string TargetKey, string Key), Guid>(
                SessionEntityKeyComparer.Instance
            );

            if (remainingForRegistry.Count > 0)
            {
                foreach (var targetKey in targetKeys)
                {
                    if (!_entityTypeRegistry.IsRegistered(targetKey))
                        continue;

                    var unmatchedForTarget = remainingForRegistry
                        .Where(k => !targetKeys.Any(tk => regHits.ContainsKey((tk, k))))
                        .ToList();
                    if (unmatchedForTarget.Count == 0)
                        break;

                    foreach (var batch in unmatchedForTarget.Chunk(200))
                    {
                        var res = await _entityLookupRegistry.ResolveByNaturalKeysBatchAsync(
                            targetKey,
                            batch,
                            ct
                        );
                        if (res.IsSuccess)
                        {
                            foreach (var kv in res.Value)
                            {
                                if (!string.IsNullOrWhiteSpace(kv.Key))
                                    regHits[(targetKey, kv.Key.Trim())] = kv.Value.Id;
                            }
                        }
                    }
                }
            }

            foreach (var p in payloads)
            {
                if (p.ResolvedLookups.ContainsKey(col.Key))
                    continue;
                if (
                    !p.Values.TryGetValue(col.Key, out var rawLookup)
                    || string.IsNullOrWhiteSpace(rawLookup)
                )
                    continue;

                var trimmedLookup = rawLookup.Trim();
                foreach (var targetKey in targetKeys)
                {
                    if (extHits.TryGetValue((targetKey, trimmedLookup), out var extId))
                    {
                        p.ResolvedLookups[col.Key] = extId;
                        sessionResolvedKeys[(targetKey, trimmedLookup)] = extId;
                        break;
                    }

                    if (regHits.TryGetValue((targetKey, trimmedLookup), out var regId))
                    {
                        p.ResolvedLookups[col.Key] = regId;
                        sessionResolvedKeys[(targetKey, trimmedLookup)] = regId;
                        break;
                    }
                }
            }
        }
    }

    private async Task ResolveExternalKeysForUpdateAsync(
        Guid tenantId,
        string entityKey,
        IReadOnlyList<DataExchangeRowPayload> payloads,
        Dictionary<(string EntityKey, string Key), Guid> sessionResolvedKeys,
        CancellationToken ct
    )
    {
        var unresolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in payloads)
        {
            if (p.ResolvedLookups.ContainsKey("ExternalKey"))
                continue;

            var cleanExt = ResolveTrimmedExternalKey(p);
            if (cleanExt is null)
                continue;

            if (sessionResolvedKeys.TryGetValue((entityKey, cleanExt), out var hit))
                p.ResolvedLookups["ExternalKey"] = hit;
            else
                unresolved.Add(cleanExt);
        }

        if (unresolved.Count == 0)
            return;

        var extHits = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (
            var local in _db.ExternalLegacyKeyMaps.Local.Where(m =>
                !m.IsDeleted
                && m.TenantId == tenantId
                && string.Equals(m.EntityKey, entityKey, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            if (!string.IsNullOrWhiteSpace(local.ExternalKey))
                extHits.TryAdd(local.ExternalKey.Trim(), local.InternalEntityId);
        }

        var remaining = unresolved.Where(k => !extHits.ContainsKey(k)).ToList();
        if (remaining.Count > 0)
        {
            var lowerKeys = remaining.Select(k => k.ToLowerInvariant()).Distinct().ToList();
            var dbRows = await _db
                .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(m =>
                    !m.IsDeleted
                    && m.TenantId == tenantId
                    && m.EntityKey == entityKey
                    && lowerKeys.Contains(m.ExternalKey.ToLower())
                )
                .Select(m => new { m.ExternalKey, m.InternalEntityId })
                .ToListAsync(ct);

            foreach (var m in dbRows)
            {
                if (!string.IsNullOrWhiteSpace(m.ExternalKey))
                    extHits.TryAdd(m.ExternalKey.Trim(), m.InternalEntityId);
            }
        }

        foreach (var p in payloads)
        {
            if (p.ResolvedLookups.ContainsKey("ExternalKey"))
                continue;

            var cleanExt = ResolveTrimmedExternalKey(p);
            if (cleanExt is not null && extHits.TryGetValue(cleanExt, out var entityId))
            {
                p.ResolvedLookups["ExternalKey"] = entityId;
                sessionResolvedKeys[(entityKey, cleanExt)] = entityId;
            }
        }
    }

    private sealed record StagedLegacyKeyMapCandidate(
        int RowNumber,
        string? NaturalKey,
        IReadOnlyList<string> SecondaryKeys,
        ExternalLegacyKeyMap Map
    );

    private static string? ResolveTrimmedExternalKey(DataExchangeRowPayload payload)
    {
        var raw = !string.IsNullOrWhiteSpace(payload.ExternalKey)
            ? payload.ExternalKey
            : (payload.Values.TryGetValue("ExternalKey", out var fromValues) ? fromValues : null);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    private async Task<List<DataExchangeRowPayload>> FilterInsertExternalKeyConflictsAsync(
        List<DataExchangeRowPayload> chunkPayloads,
        Dictionary<int, IReadOnlyDictionary<string, string?>> rawByRowNumber,
        Dictionary<int, string?> parentRefByRowNumber,
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        CancellationToken ct
    )
    {
        if (sheetCtx.Spec.Mode != DataExchangeImportMode.Insert || chunkPayloads.Count == 0)
            return chunkPayloads;

        var desc = sheetCtx.Descriptor;
        var tenantId = sheetCtx.TenantId;

        var lowerKeys = chunkPayloads
            .Select(ResolveTrimmedExternalKey)
            .Where(k => k is not null)
            .Select(k => k!.ToLowerInvariant())
            .Distinct()
            .ToList();

        if (lowerKeys.Count == 0)
            return chunkPayloads;

        var existingRows = await _db
            .ExternalLegacyKeyMaps.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                !m.IsDeleted
                && m.TenantId == tenantId
                && m.EntityKey == desc.EntityKey
                && lowerKeys.Contains(m.ExternalKey.ToLower())
            )
            .Select(m => new { m.ExternalKey, m.InternalEntityId })
            .ToListAsync(ct);

        var existingByExtKey = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in existingRows)
        {
            if (!string.IsNullOrWhiteSpace(row.ExternalKey))
                existingByExtKey.TryAdd(row.ExternalKey.Trim(), row.InternalEntityId);
        }

        foreach (
            var local in _db.ExternalLegacyKeyMaps.Local.Where(m =>
                !m.IsDeleted
                && m.TenantId == tenantId
                && string.Equals(m.EntityKey, desc.EntityKey, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            if (!string.IsNullOrWhiteSpace(local.ExternalKey))
                existingByExtKey.TryAdd(local.ExternalKey.Trim(), local.InternalEntityId);
        }

        if (existingByExtKey.Count == 0)
            return chunkPayloads;

        var filtered = new List<DataExchangeRowPayload>(chunkPayloads.Count);
        var preRejectedRows = new HashSet<int>();

        foreach (var payload in chunkPayloads)
        {
            var cleanExt = ResolveTrimmedExternalKey(payload);
            if (
                cleanExt is not null
                && existingByExtKey.TryGetValue(cleanExt, out var existingEntityId)
            )
            {
                preRejectedRows.Add(payload.RowNumber);
                var rawCells = rawByRowNumber.TryGetValue(payload.RowNumber, out var foundCells)
                    ? foundCells
                    : new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

                sheetCtx.SheetRejectedRows.Add(
                    new RejectedWorkbookRow(
                        payload.RowNumber,
                        "EXTERNAL_KEY_CONFLICT",
                        "ExternalKey",
                        $"External key '{cleanExt}' is already mapped to entity '{existingEntityId}' and cannot be reassigned in Insert mode.",
                        parentRefByRowNumber.GetValueOrDefault(payload.RowNumber),
                        RedactSensitiveRawCells(rawCells, sheetCtx)
                    )
                );

                var nk =
                    sheetCtx.NaturalKeyColumn is not null
                    && payload.Values.TryGetValue(sheetCtx.NaturalKeyColumn.Key, out var nkv)
                        ? nkv
                        : null;
                var secKeys = ExtractSecondaryLookupKeys(desc, payload.Values, nk);
                RecordFailedKeys(state.FailedKeysByEntity, desc.EntityKey, cleanExt, nk, secKeys);
                continue;
            }

            filtered.Add(payload);
        }

        if (preRejectedRows.Count > 0 && sheetCtx.Pass2SelfFkPayloads.Count > 0)
            sheetCtx.Pass2SelfFkPayloads.RemoveAll(x =>
                preRejectedRows.Contains(x.Payload.RowNumber)
            );

        return filtered;
    }

    private async Task StageExternalLegacyKeyMapsAsync(
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        IReadOnlyList<StagedLegacyKeyMapCandidate> candidates,
        Dictionary<int, IReadOnlyDictionary<string, string?>> rawByRowNumber,
        Dictionary<int, string?> parentRefByRowNumber,
        HashSet<int> chunkRejectedRows,
        CancellationToken ct
    )
    {
        if (candidates.Count == 0)
            return;

        var desc = sheetCtx.Descriptor;
        var tenantId = sheetCtx.TenantId;

        var distinct = candidates
            .GroupBy(x => x.Map.ExternalKey.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        var lowerKeys = distinct
            .Select(x => x.Map.ExternalKey.ToLowerInvariant())
            .Distinct()
            .ToList();
        var existingRows = await _db
            .ExternalLegacyKeyMaps.IgnoreQueryFilters()
            .Where(m =>
                !m.IsDeleted
                && m.TenantId == tenantId
                && m.EntityKey == desc.EntityKey
                && lowerKeys.Contains(m.ExternalKey.ToLower())
            )
            .ToListAsync(ct);

        var existing = new Dictionary<string, ExternalLegacyKeyMap>(
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var row in existingRows)
            existing.TryAdd(row.ExternalKey.Trim(), row);

        foreach (
            var local in _db.ExternalLegacyKeyMaps.Local.Where(m =>
                !m.IsDeleted
                && m.TenantId == tenantId
                && string.Equals(m.EntityKey, desc.EntityKey, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            existing.TryAdd(local.ExternalKey.Trim(), local);
        }

        var stagedMutation = false;
        var pendingSuccessCandidates = new List<StagedLegacyKeyMapCandidate>(distinct.Count);

        foreach (var cand in distinct)
        {
            var cleanExt = cand.Map.ExternalKey.Trim();
            if (existing.TryGetValue(cleanExt, out var found))
            {
                if (
                    sheetCtx.Spec.Mode == DataExchangeImportMode.Insert
                    && found.InternalEntityId != cand.Map.InternalEntityId
                )
                {
                    RejectExternalKeyConflictCandidate(
                        cand,
                        cleanExt,
                        found.InternalEntityId,
                        desc,
                        sheetCtx,
                        state,
                        rawByRowNumber,
                        parentRefByRowNumber,
                        chunkRejectedRows
                    );
                    continue;
                }

                if (
                    found.InternalEntityId != cand.Map.InternalEntityId
                    || found.JobId != cand.Map.JobId
                )
                {
                    found.InternalEntityId = cand.Map.InternalEntityId;
                    found.JobId = cand.Map.JobId;
                    stagedMutation = true;
                }
            }
            else
            {
                _db.ExternalLegacyKeyMaps.Add(cand.Map);
                existing[cleanExt] = cand.Map;
                stagedMutation = true;
            }

            pendingSuccessCandidates.Add(cand);
        }

        if (stagedMutation)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
            {
                _logger.LogWarning(
                    ex,
                    "Constraint collision while persisting external legacy key maps for tenant {TenantId}, entity {EntityKey}, job {JobId}; recovering per key.",
                    tenantId,
                    desc.EntityKey,
                    sheetCtx.Job.Id
                );

                foreach (
                    var entry in _db
                        .ChangeTracker.Entries<ExternalLegacyKeyMap>()
                        .Where(e => e.State == EntityState.Added)
                        .ToList()
                )
                {
                    entry.State = EntityState.Detached;
                }

                foreach (
                    var entry in _db
                        .ChangeTracker.Entries<ExternalLegacyKeyMap>()
                        .Where(e => e.State == EntityState.Modified)
                        .ToList()
                )
                {
                    await entry.ReloadAsync(CancellationToken.None);
                }

                var refreshedRows = await _db
                    .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(m =>
                        !m.IsDeleted
                        && m.TenantId == tenantId
                        && m.EntityKey == desc.EntityKey
                        && lowerKeys.Contains(m.ExternalKey.ToLower())
                    )
                    .ToListAsync(ct);

                var refreshed = new Dictionary<string, ExternalLegacyKeyMap>(
                    StringComparer.OrdinalIgnoreCase
                );
                foreach (var row in refreshedRows)
                    refreshed.TryAdd(row.ExternalKey.Trim(), row);

                var rejectedMapKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var cand in pendingSuccessCandidates)
                {
                    var cleanExt = cand.Map.ExternalKey.Trim();
                    if (refreshed.TryGetValue(cleanExt, out var raced))
                    {
                        if (
                            sheetCtx.Spec.Mode == DataExchangeImportMode.Insert
                            && raced.InternalEntityId != cand.Map.InternalEntityId
                        )
                        {
                            RejectExternalKeyConflictCandidate(
                                cand,
                                cleanExt,
                                raced.InternalEntityId,
                                desc,
                                sheetCtx,
                                state,
                                rawByRowNumber,
                                parentRefByRowNumber,
                                chunkRejectedRows
                            );
                            rejectedMapKeys.Add(cleanExt);
                            continue;
                        }

                        if (
                            raced.InternalEntityId != cand.Map.InternalEntityId
                            || raced.JobId != cand.Map.JobId
                        )
                        {
                            var tracked = await _db
                                .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                                .FirstOrDefaultAsync(m => m.Id == raced.Id && !m.IsDeleted, ct);
                            if (tracked is not null)
                            {
                                tracked.InternalEntityId = cand.Map.InternalEntityId;
                                tracked.JobId = cand.Map.JobId;
                                await _db.SaveChangesAsync(ct);
                            }
                        }

                        continue;
                    }

                    var singleMap = new ExternalLegacyKeyMap
                    {
                        Id = Guid.NewGuid(),
                        TenantId = cand.Map.TenantId,
                        EntityKey = cand.Map.EntityKey,
                        ExternalKey = cleanExt,
                        InternalEntityId = cand.Map.InternalEntityId,
                        JobId = cand.Map.JobId,
                    };
                    _db.ExternalLegacyKeyMaps.Add(singleMap);

                    try
                    {
                        await _db.SaveChangesAsync(ct);
                    }
                    catch (DbUpdateException singleEx)
                        when (singleEx is not DbUpdateConcurrencyException)
                    {
                        _logger.LogWarning(
                            singleEx,
                            "Per-key collision during external legacy key map recovery for tenant {TenantId}, entity {EntityKey}, external key {ExternalKey}.",
                            tenantId,
                            desc.EntityKey,
                            cleanExt
                        );
                        _db.Entry(singleMap).State = EntityState.Detached;

                        var lowerSingle = cleanExt.ToLowerInvariant();
                        var racedSingle = await _db
                            .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                            .AsNoTracking()
                            .FirstOrDefaultAsync(
                                m =>
                                    !m.IsDeleted
                                    && m.TenantId == tenantId
                                    && m.EntityKey == desc.EntityKey
                                    && m.ExternalKey.ToLower() == lowerSingle,
                                ct
                            );

                        if (
                            racedSingle is not null
                            && racedSingle.InternalEntityId == cand.Map.InternalEntityId
                        )
                            continue;

                        if (
                            racedSingle is not null
                            && sheetCtx.Spec.Mode != DataExchangeImportMode.Insert
                        )
                        {
                            var tracked = await _db
                                .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                                .FirstOrDefaultAsync(
                                    m => m.Id == racedSingle.Id && !m.IsDeleted,
                                    ct
                                );
                            if (tracked is not null)
                            {
                                tracked.InternalEntityId = cand.Map.InternalEntityId;
                                tracked.JobId = cand.Map.JobId;
                                await _db.SaveChangesAsync(ct);
                                continue;
                            }
                        }

                        RejectExternalKeyConflictCandidate(
                            cand,
                            cleanExt,
                            racedSingle?.InternalEntityId,
                            desc,
                            sheetCtx,
                            state,
                            rawByRowNumber,
                            parentRefByRowNumber,
                            chunkRejectedRows
                        );
                        rejectedMapKeys.Add(cleanExt);
                    }
                }

                if (rejectedMapKeys.Count > 0)
                    pendingSuccessCandidates.RemoveAll(c =>
                        rejectedMapKeys.Contains(c.Map.ExternalKey.Trim())
                    );
            }
        }

        foreach (var cand in pendingSuccessCandidates)
            state.SessionResolvedKeys[(desc.EntityKey, cand.Map.ExternalKey.Trim())] =
                cand.Map.InternalEntityId;
    }

    private void RejectExternalKeyConflictCandidate(
        StagedLegacyKeyMapCandidate cand,
        string cleanExt,
        Guid? existingEntityId,
        DataExchangeEntityDescriptor desc,
        ImportSheetExecutionContext sheetCtx,
        ImportExecutionAccumulator state,
        Dictionary<int, IReadOnlyDictionary<string, string?>> rawByRowNumber,
        Dictionary<int, string?> parentRefByRowNumber,
        HashSet<int> chunkRejectedRows
    )
    {
        if (chunkRejectedRows.Add(cand.RowNumber))
        {
            var rawCells = rawByRowNumber.TryGetValue(cand.RowNumber, out var foundCells)
                ? foundCells
                : new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

            var message = existingEntityId.HasValue
                ? $"External key '{cleanExt}' is already mapped to entity '{existingEntityId.Value}' and cannot be reassigned in Insert mode."
                : $"External key '{cleanExt}' could not be persisted due to a concurrent key-mapping collision.";

            sheetCtx.SheetRejectedRows.Add(
                new RejectedWorkbookRow(
                    cand.RowNumber,
                    "EXTERNAL_KEY_CONFLICT",
                    "ExternalKey",
                    message,
                    parentRefByRowNumber.GetValueOrDefault(cand.RowNumber),
                    RedactSensitiveRawCells(rawCells, sheetCtx)
                )
            );
        }

        RecordFailedKeys(
            state.FailedKeysByEntity,
            desc.EntityKey,
            cleanExt,
            cand.NaturalKey,
            cand.SecondaryKeys
        );
    }

    private async Task PersistExternalLegacyKeyMapsAsync(
        Guid tenantId,
        List<ExternalLegacyKeyMap> candidates,
        CancellationToken ct
    )
    {
        var distinct = candidates
            .GroupBy(x => (x.EntityKey.ToLowerInvariant(), x.ExternalKey.ToLowerInvariant()))
            .Select(g => g.Last())
            .ToList();

        foreach (
            var groupByEntity in distinct.GroupBy(
                x => x.EntityKey,
                StringComparer.OrdinalIgnoreCase
            )
        )
        {
            var lowerKeys = groupByEntity
                .Select(x => x.ExternalKey.ToLowerInvariant())
                .Distinct()
                .ToList();
            var existingRows = await _db
                .ExternalLegacyKeyMaps.IgnoreQueryFilters()
                .Where(m =>
                    !m.IsDeleted
                    && m.TenantId == tenantId
                    && m.EntityKey == groupByEntity.Key
                    && lowerKeys.Contains(m.ExternalKey.ToLower())
                )
                .ToListAsync(ct);

            var existing = new Dictionary<string, ExternalLegacyKeyMap>(
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var row in existingRows)
                existing.TryAdd(row.ExternalKey.Trim(), row);

            foreach (var item in groupByEntity)
            {
                if (existing.TryGetValue(item.ExternalKey.Trim(), out var found))
                {
                    found.InternalEntityId = item.InternalEntityId;
                    found.JobId = item.JobId;
                }
                else
                {
                    _db.ExternalLegacyKeyMaps.Add(item);
                    existing[item.ExternalKey.Trim()] = item;
                }
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private static List<string> ExtractSecondaryLookupKeys(
        DataExchangeEntityDescriptor desc,
        IReadOnlyDictionary<string, string?> values,
        string? primaryNaturalKey
    )
    {
        var results = new List<string>();
        foreach (var col in desc.Columns)
        {
            if (
                col.IsAutoGenerated
                || col.Direction == DataExchangeFieldDirection.ExportOnly
                || col.DataType
                    is not (DataExchangeColumnType.String or DataExchangeColumnType.Email)
                || !IsSecondaryLookupKeyColumn(desc.EntityKey, col.Key)
            )
            {
                continue;
            }

            if (!values.TryGetValue(col.Key, out var raw) || string.IsNullOrWhiteSpace(raw))
                continue;

            var trimmed = raw.Trim();
            if (
                SpreadsheetValueNormalizer.IsNullPlaceholder(trimmed)
                || SpreadsheetValueNormalizer.LooksLikeRawGuid(trimmed)
                || string.Equals(
                    trimmed,
                    primaryNaturalKey?.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                continue;
            }

            results.Add(trimmed);
        }

        return results;
    }

    private static bool IsSecondaryLookupKeyColumn(string entityKey, string columnKey) =>
        columnKey.Trim().ToLowerInvariant() switch
        {
            "title"
            or "code"
            or "name"
            or "fullnameen"
            or "fullnamear"
            or "organizationnameen"
            or "organizationnamear" => true,
            "email" => !string.Equals(entityKey, "crm.account", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };

    private static void RecordFailedKeys(
        Dictionary<string, HashSet<string>> failedKeysByEntity,
        string entityKey,
        string? externalKey,
        string? naturalKey,
        IEnumerable<string>? secondaryKeys = null
    )
    {
        if (!failedKeysByEntity.TryGetValue(entityKey, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            failedKeysByEntity[entityKey] = set;
        }
        if (!string.IsNullOrWhiteSpace(externalKey))
            set.Add(externalKey.Trim());
        if (!string.IsNullOrWhiteSpace(naturalKey))
            set.Add(naturalKey.Trim());
        if (secondaryKeys is not null)
        {
            foreach (var sec in secondaryKeys)
            {
                if (!string.IsNullOrWhiteSpace(sec))
                    set.Add(sec.Trim());
            }
        }
    }

    private static void RecordRawFailedKeyFallbacks(
        Dictionary<string, HashSet<string>> failedKeysByEntity,
        string entityKey,
        DataExchangeColumnDescriptor? naturalKeyCol,
        IReadOnlyList<DataExchangeColumnMapping> mappings,
        IReadOnlyDictionary<string, string?> rawCells
    )
    {
        if (!failedKeysByEntity.TryGetValue(entityKey, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            failedKeysByEntity[entityKey] = set;
        }

        foreach (var mapping in mappings)
        {
            if (string.IsNullOrWhiteSpace(mapping.TargetFieldKey))
                continue;

            var isIdentifier =
                string.Equals(
                    mapping.TargetFieldKey,
                    "ExternalKey",
                    StringComparison.OrdinalIgnoreCase
                )
                || (
                    naturalKeyCol is not null
                    && string.Equals(
                        mapping.TargetFieldKey,
                        naturalKeyCol.Key,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                || IsSecondaryLookupKeyColumn(entityKey, mapping.TargetFieldKey);

            if (!isIdentifier)
                continue;

            if (
                rawCells.TryGetValue(mapping.SourceColumnHeader, out var rawVal)
                && !string.IsNullOrWhiteSpace(rawVal)
            )
                set.Add(rawVal.Trim());
        }
    }

    private sealed class SessionEntityKeyComparer
        : IEqualityComparer<(string EntityKey, string Key)>
    {
        public static readonly SessionEntityKeyComparer Instance = new();

        public bool Equals((string EntityKey, string Key) x, (string EntityKey, string Key) y) =>
            string.Equals(x.EntityKey, y.EntityKey, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Key, y.Key, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string EntityKey, string Key) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.EntityKey ?? string.Empty),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key ?? string.Empty)
            );
    }
}
