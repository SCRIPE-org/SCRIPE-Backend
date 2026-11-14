using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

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
        CancellationToken ct
    )
    {
        var lookupCols = desc.Columns
            .Where(c => c.DataType == DataExchangeColumnType.Lookup && !string.IsNullOrWhiteSpace(c.LookupEntityKey))
            .ToList();

        foreach (var col in lookupCols)
        {
            var targetKey = col.LookupEntityKey!;
            var unresolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in payloads)
            {
                if (!p.Values.TryGetValue(col.Key, out var rawLookup) || string.IsNullOrWhiteSpace(rawLookup))
                    continue;

                var trimmedLookup = rawLookup.Trim();
                if (sessionResolvedKeys.TryGetValue((targetKey, trimmedLookup), out var hit))
                    p.ResolvedLookups[col.Key] = hit;
                else
                    unresolved.Add(trimmedLookup);
            }

            if (unresolved.Count == 0)
                continue;

            // Check persistent ExternalLegacyKeyMaps first (case-insensitive across SQL Server, PostgreSQL, Oracle, and InMemory)
            var unresolvedLower = unresolved.Select(k => k.ToLowerInvariant()).Distinct().ToList();
            var extRows = await _db.ExternalLegacyKeyMaps
                .AsNoTracking()
                .Where(m => !m.IsDeleted && m.TenantId == tenantId && m.EntityKey == targetKey && unresolvedLower.Contains(m.ExternalKey.ToLower()))
                .Select(m => new { m.ExternalKey, m.InternalEntityId })
                .ToListAsync(ct);

            var extHits = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in extRows)
            {
                if (!string.IsNullOrWhiteSpace(m.ExternalKey))
                    extHits.TryAdd(m.ExternalKey.Trim(), m.InternalEntityId);
            }

            // Resolve remaining keys through IEntityLookupRegistry in <= 200-key sub-batches
            var remainingForRegistry = unresolved.Where(k => !extHits.ContainsKey(k)).ToList();
            var regHits = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

            if (remainingForRegistry.Count > 0 && _entityTypeRegistry.IsRegistered(targetKey))
            {
                foreach (var batch in remainingForRegistry.Chunk(200))
                {
                    var res = await _entityLookupRegistry.ResolveByNaturalKeysBatchAsync(targetKey, batch, ct);
                    if (res.IsSuccess)
                    {
                        foreach (var kv in res.Value)
                        {
                            if (!string.IsNullOrWhiteSpace(kv.Key))
                                regHits[kv.Key.Trim()] = kv.Value.Id;
                        }
                    }
                }
            }

            foreach (var p in payloads)
            {
                if (p.ResolvedLookups.ContainsKey(col.Key))
                    continue;
                if (!p.Values.TryGetValue(col.Key, out var rawLookup) || string.IsNullOrWhiteSpace(rawLookup))
                    continue;

                var trimmedLookup = rawLookup.Trim();
                if (extHits.TryGetValue(trimmedLookup, out var extId))
                {
                    p.ResolvedLookups[col.Key] = extId;
                    sessionResolvedKeys[(targetKey, trimmedLookup)] = extId;
                }
                else if (regHits.TryGetValue(trimmedLookup, out var regId))
                {
                    p.ResolvedLookups[col.Key] = regId;
                    sessionResolvedKeys[(targetKey, trimmedLookup)] = regId;
                }
            }
        }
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

        foreach (var groupByEntity in distinct.GroupBy(x => x.EntityKey, StringComparer.OrdinalIgnoreCase))
        {
            var keys = groupByEntity.Select(x => x.ExternalKey).ToList();
            var existing = await _db.ExternalLegacyKeyMaps
                .Where(m => !m.IsDeleted && m.TenantId == tenantId && m.EntityKey == groupByEntity.Key && keys.Contains(m.ExternalKey))
                .ToDictionaryAsync(m => m.ExternalKey, StringComparer.OrdinalIgnoreCase, ct);

            foreach (var item in groupByEntity)
            {
                if (existing.TryGetValue(item.ExternalKey, out var found))
                {
                    found.InternalEntityId = item.InternalEntityId;
                    found.JobId = item.JobId;
                }
                else
                {
                    _db.ExternalLegacyKeyMaps.Add(item);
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
                || col.DataType is not (DataExchangeColumnType.String or DataExchangeColumnType.Email)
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
                || string.Equals(trimmed, primaryNaturalKey?.Trim(), StringComparison.OrdinalIgnoreCase)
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
            "title" or "code" or "name" or "fullnameen" or "fullnamear" or "organizationnameen" or "organizationnamear" => true,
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
                string.Equals(mapping.TargetFieldKey, "ExternalKey", StringComparison.OrdinalIgnoreCase)
                || (naturalKeyCol is not null && string.Equals(mapping.TargetFieldKey, naturalKeyCol.Key, StringComparison.OrdinalIgnoreCase))
                || IsSecondaryLookupKeyColumn(entityKey, mapping.TargetFieldKey);

            if (!isIdentifier)
                continue;

            if (rawCells.TryGetValue(mapping.SourceColumnHeader, out var rawVal) && !string.IsNullOrWhiteSpace(rawVal))
                set.Add(rawVal.Trim());
        }
    }

    private sealed class SessionEntityKeyComparer : IEqualityComparer<(string EntityKey, string Key)>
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
