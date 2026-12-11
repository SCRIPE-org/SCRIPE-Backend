using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Streaming export workbook builder and batched custom-field enrichment
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task<int> WriteExportArtifactAsync(
        Stream destination,
        Guid tenantId,
        IEntityDataExchangeProvider provider,
        DataExchangeEntityDescriptor effectiveDesc,
        IReadOnlySet<string> restrictedFields,
        DataExchangeExportRequestDto request,
        SpreadsheetFormat fmt,
        CancellationToken ct,
        Func<int, Task>? onProgressBatch = null
    )
    {
        var exportCols = effectiveDesc
            .Columns.Where(c => c.Direction != DataExchangeFieldDirection.ImportOnly)
            .ToList();

        if (request.SelectedColumns is { Count: > 0 })
        {
            var selectedSet = request.SelectedColumns.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var filtered = exportCols.Where(c => selectedSet.Contains(c.Key)).ToList();
            if (filtered.Count > 0)
                exportCols = filtered;
        }

        var cfColumns = exportCols
            .Where(c => c.Key.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var requestedHasId = exportCols.Any(c =>
            string.Equals(c.Key, "Id", StringComparison.OrdinalIgnoreCase)
        );
        var providerSelectedColumns = exportCols.Select(c => c.Key).ToList();
        if (cfColumns.Count > 0 && !requestedHasId && !restrictedFields.Contains("Id"))
        {
            providerSelectedColumns.Add("Id");
        }
        var permissionResource = ResolvePermissionResource(effectiveDesc);

        var rowsStream = StreamMergedExportRowsAsync(
            provider,
            new DataExchangeExportQuery(
                TenantId: tenantId,
                Search: request.Search,
                SelectedColumns: providerSelectedColumns,
                Filters: request.Filters,
                RestrictedFields: restrictedFields,
                MaxRows: Math.Max(1, _options.MaxExportRows)
            ),
            effectiveDesc.EntityKey,
            permissionResource,
            includeCustomFields: cfColumns.Count > 0,
            stripPublicIdAfterEnrichment: !requestedHasId,
            restrictedFields,
            ct
        );

        var includeAr = string.Equals(request.Locale, "ar", StringComparison.OrdinalIgnoreCase);
        var counter = new RowCountHolder();
        await _streamEngine.WriteDataWorkbookAsync(
            destination,
            fmt,
            MakeSafeSheetName(effectiveDesc.DisplayNameEn),
            exportCols,
            CountRowsAsync(
                rowsStream,
                counter,
                Math.Clamp(_options.HeartbeatBatchInterval, 1, 10_000),
                onProgressBatch,
                ct
            ),
            includeAr,
            ct
        );

        return counter.Count;
    }

    private async IAsyncEnumerable<
        IReadOnlyDictionary<string, string?>
    > StreamMergedExportRowsAsync(
        IEntityDataExchangeProvider provider,
        DataExchangeExportQuery query,
        string entityKey,
        string permissionResource,
        bool includeCustomFields,
        bool stripPublicIdAfterEnrichment,
        IReadOnlySet<string> restrictedFields,
        [EnumeratorCancellation] CancellationToken ct
    )
    {
        var batch = new List<IReadOnlyDictionary<string, string?>>(250);
        await foreach (var row in provider.ExportRowsAsync(query, ct))
        {
            batch.Add(row);
            if (batch.Count >= 250)
            {
                await EnrichCustomFieldsBatchAsync(
                    batch,
                    entityKey,
                    permissionResource,
                    includeCustomFields,
                    stripPublicIdAfterEnrichment,
                    restrictedFields,
                    ct
                );
                foreach (var enriched in batch)
                    yield return enriched;
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await EnrichCustomFieldsBatchAsync(
                batch,
                entityKey,
                permissionResource,
                includeCustomFields,
                stripPublicIdAfterEnrichment,
                restrictedFields,
                ct
            );
            foreach (var enriched in batch)
                yield return enriched;
        }
    }

    private async Task EnrichCustomFieldsBatchAsync(
        List<IReadOnlyDictionary<string, string?>> batch,
        string entityKey,
        string permissionResource,
        bool includeCustomFields,
        bool stripPublicIdAfterEnrichment,
        IReadOnlySet<string> restrictedFields,
        CancellationToken ct
    )
    {
        IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string?>>? cfValues = null;
        var idByRowIndex = new Dictionary<int, Guid>();

        if (includeCustomFields)
        {
            for (var i = 0; i < batch.Count; i++)
            {
                if (TryExtractEntityGuid(batch[i], out var ownerId))
                    idByRowIndex[i] = ownerId;
            }

            if (idByRowIndex.Count > 0)
            {
                cfValues = await _customFieldBridge.GetExportValuesBatchAsync(
                    entityKey,
                    permissionResource,
                    idByRowIndex.Values.Distinct().ToList(),
                    restrictedFields,
                    ct
                );
            }
        }

        for (var i = 0; i < batch.Count; i++)
        {
            var row = batch[i];
            var hasCfValues =
                cfValues is not null
                && idByRowIndex.TryGetValue(i, out var ownerId)
                && cfValues.TryGetValue(ownerId, out var cfDict)
                && cfDict.Count > 0;
            var hasInternalKeys = row.Keys.Any(DataExchangeInternalKeys.IsInternalKey);
            var shouldStripId = stripPublicIdAfterEnrichment && row.ContainsKey("Id");

            if (!hasCfValues && !hasInternalKeys && !shouldStripId)
                continue;

            var sanitized = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in row)
            {
                if (DataExchangeInternalKeys.IsInternalKey(kv.Key))
                    continue;
                if (
                    stripPublicIdAfterEnrichment
                    && string.Equals(kv.Key, "Id", StringComparison.OrdinalIgnoreCase)
                )
                    continue;

                sanitized[kv.Key] = kv.Value;
            }

            if (
                cfValues is not null
                && idByRowIndex.TryGetValue(i, out var matchedOwnerId)
                && cfValues.TryGetValue(matchedOwnerId, out var cfValuesForRow)
            )
            {
                foreach (var kv in cfValuesForRow)
                {
                    if (!DataExchangeInternalKeys.IsInternalKey(kv.Key))
                        sanitized[kv.Key] = kv.Value;
                }
            }

            batch[i] = sanitized;
        }
    }

    private bool TryExtractEntityGuid(IReadOnlyDictionary<string, string?> row, out Guid entityId)
    {
        if (
            row.TryGetValue(DataExchangeInternalKeys.TransientEntityId, out var transientRaw)
            && TryResolveEntityGuid(transientRaw, out entityId)
        )
        {
            return true;
        }

        if (
            row.TryGetValue("Id", out var publicRaw)
            && TryResolveEntityGuid(publicRaw, out entityId)
        )
        {
            return true;
        }

        entityId = Guid.Empty;
        return false;
    }

    private bool TryResolveEntityGuid(string? raw, out Guid entityId)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            entityId = Guid.Empty;
            return false;
        }

        var trimmed = raw.Trim();
        if (Guid.TryParse(trimmed, out var parsed) && parsed != Guid.Empty)
        {
            entityId = parsed;
            return true;
        }

        if (_idEncryption is not null)
        {
            var decrypted = _idEncryption.TryDecrypt(trimmed);
            if (decrypted is null && trimmed.StartsWith('\'') && trimmed.Length > 1)
                decrypted = _idEncryption.TryDecrypt(trimmed[1..]);

            if (decrypted is { } valid && valid != Guid.Empty)
            {
                entityId = valid;
                return true;
            }
        }

        entityId = Guid.Empty;
        return false;
    }

    private static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> CountRowsAsync(
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> source,
        RowCountHolder holder,
        int heartbeatBatchInterval,
        Func<int, Task>? onProgressBatch,
        [EnumeratorCancellation] CancellationToken ct
    )
    {
        await foreach (var row in source.WithCancellation(ct))
        {
            holder.Count++;
            if (onProgressBatch is not null && holder.Count % heartbeatBatchInterval == 0)
            {
                await onProgressBatch(holder.Count);
            }
            yield return row;
        }
    }

    private sealed class RowCountHolder
    {
        public int Count { get; set; }
    }
}
