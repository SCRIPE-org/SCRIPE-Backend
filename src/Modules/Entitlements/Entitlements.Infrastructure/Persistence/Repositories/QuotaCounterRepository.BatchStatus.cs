using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Batched read-only quota status lookup helpers for <see cref="QuotaCounterRepository"/>.
/// </summary>
public partial class QuotaCounterRepository
{
    private const int QuotaResourceBatchChunkSize = 500;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, QuotaCounterSnapshot>?> GetQuotaStatusesAsync(
        Guid tenantId,
        IReadOnlyCollection<string>? resourceTypes = null,
        CancellationToken ct = default
    )
    {
        var filterSet = resourceTypes
            ?.Where(static r => !string.IsNullOrWhiteSpace(r))
            .Select(static r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (resourceTypes is { Count: > 0 } && filterSet is { Length: 0 })
        {
            return new Dictionary<string, QuotaCounterSnapshot>(StringComparer.OrdinalIgnoreCase);
        }

        List<QuotaCounter> counters;
        if (filterSet is { Length: > 0 })
        {
            counters = new List<QuotaCounter>(filterSet.Length);
            foreach (var chunk in filterSet.Chunk(QuotaResourceBatchChunkSize))
            {
                var rows = await _db
                    .QuotaCounters.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(q =>
                        q.TenantId == tenantId && !q.IsDeleted && chunk.Contains(q.ResourceType)
                    )
                    .ToListAsync(ct);
                counters.AddRange(rows);
            }
        }
        else
        {
            counters = await _db
                .QuotaCounters.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(q => q.TenantId == tenantId && !q.IsDeleted)
                .ToListAsync(ct);
        }

        var result = new Dictionary<string, QuotaCounterSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var counter in counters)
        {
            var remaining =
                counter.Max == -1
                    ? int.MaxValue
                    : Math.Max(0, counter.Max - counter.Used - counter.Reserved);

            int? poolMax = null;
            int? poolUsage = null;
            if (counter.PoolRootTenantId.HasValue)
            {
                var (rootCounter, computedPoolUsage) = await GetPoolCounterAndUsageAsync(
                    counter.PoolRootTenantId.Value,
                    counter.ResourceType,
                    ct
                );

                if (rootCounter is not null && rootCounter.PoolMax != -1)
                {
                    poolMax = rootCounter.PoolMax;
                    poolUsage = computedPoolUsage;
                    remaining = Math.Min(
                        remaining,
                        Math.Max(0, rootCounter.PoolMax - poolUsage.Value)
                    );
                }
            }

            result[counter.ResourceType] = new QuotaCounterSnapshot(
                IsEnforced: true,
                Used: counter.Used,
                Reserved: counter.Reserved,
                MaxLimit: counter.Max,
                RemainingSlots: remaining,
                PoolRootTenantId: counter.PoolRootTenantId,
                PoolMax: poolMax,
                PoolUsage: poolUsage
            );
        }

        if (filterSet is { Length: > 0 })
        {
            foreach (var rt in filterSet)
            {
                result.TryAdd(rt, new QuotaCounterSnapshot(false, 0, 0, -1, int.MaxValue));
            }
        }

        return result;
    }
}
