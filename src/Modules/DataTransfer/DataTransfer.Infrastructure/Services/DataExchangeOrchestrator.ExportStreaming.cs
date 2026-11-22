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
        CancellationToken ct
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
        var permissionResource = ResolvePermissionResource(effectiveDesc);

        var rowsStream = StreamMergedExportRowsAsync(
            provider,
            new DataExchangeExportQuery(
                TenantId: tenantId,
                Search: request.Search,
                SelectedColumns: exportCols.Select(c => c.Key).ToList(),
                Filters: request.Filters,
                RestrictedFields: restrictedFields,
                MaxRows: 50_000
            ),
            effectiveDesc.EntityKey,
            permissionResource,
            cfColumns.Count > 0,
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
            CountRowsAsync(rowsStream, counter, ct),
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
        IReadOnlySet<string> restrictedFields,
        CancellationToken ct
    )
    {
        if (!includeCustomFields)
            return;

        var idByRowIndex = new Dictionary<int, Guid>();
        for (var i = 0; i < batch.Count; i++)
        {
            if (batch[i].TryGetValue("Id", out var idStr) && Guid.TryParse(idStr, out var id))
                idByRowIndex[i] = id;
        }

        if (idByRowIndex.Count == 0)
            return;

        var cfValues = await _customFieldBridge.GetExportValuesBatchAsync(
            entityKey,
            permissionResource,
            idByRowIndex.Values.Distinct().ToList(),
            restrictedFields,
            ct
        );

        for (var i = 0; i < batch.Count; i++)
        {
            if (
                !idByRowIndex.TryGetValue(i, out var ownerId)
                || !cfValues.TryGetValue(ownerId, out var dict)
            )
                continue;

            var merged = new Dictionary<string, string?>(
                batch[i],
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var kv in dict)
                merged[kv.Key] = kv.Value;
            batch[i] = merged;
        }
    }

    private static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> CountRowsAsync(
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> source,
        RowCountHolder holder,
        [EnumeratorCancellation] CancellationToken ct
    )
    {
        await foreach (var row in source.WithCancellation(ct))
        {
            holder.Count++;
            yield return row;
        }
    }

    private sealed class RowCountHolder
    {
        public int Count { get; set; }
    }
}
