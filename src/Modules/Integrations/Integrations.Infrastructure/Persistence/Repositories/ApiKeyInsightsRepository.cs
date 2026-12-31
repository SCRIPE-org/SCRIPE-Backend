using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IApiKeyInsightsRepository"/>.
/// Every query uses <c>AsNoTracking()</c> and filters explicitly by <c>TenantId</c>.
/// </summary>
public sealed class ApiKeyInsightsRepository(IntegrationsDbContext db) : IApiKeyInsightsRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKey>> GetTenantKeysAsync(
        Guid tenantId,
        ApiKeyEnvironment? environment,
        CancellationToken ct = default
    )
    {
        var query = db
            .ApiKeys.AsNoTracking()
            .Where(k => !k.IsDeleted && k.TenantId == tenantId);

        if (environment.HasValue)
            query = query.Where(k => k.Environment == environment.Value);

        return await query.OrderByDescending(k => k.CreatedAt).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyDailyStats>> GetDailyStatsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> keyIds,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    )
    {
        if (keyIds.Count == 0)
            return [];

        return await db
            .ApiKeyDailyStats.AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId
                && keyIds.Contains(s.ApiKeyId)
                && s.Date >= startDate
                && s.Date <= endDate
            )
            .OrderBy(s => s.Date)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyUsageDayAggregate>> GetUsageAggregatesByDayAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> keyIds,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    )
    {
        if (keyIds.Count == 0)
            return [];

        var raw = await db
            .ApiKeyUsageLogs.AsNoTracking()
            .Where(l =>
                l.TenantId == tenantId
                && keyIds.Contains(l.ApiKeyId)
                && l.RequestedAt >= startUtc
                && l.RequestedAt < endUtcExclusive
            )
            .GroupBy(l => new
            {
                l.ApiKeyId,
                l.RequestedAt.Year,
                l.RequestedAt.Month,
                l.RequestedAt.Day,
            })
            .Select(g => new
            {
                g.Key.ApiKeyId,
                g.Key.Year,
                g.Key.Month,
                g.Key.Day,
                Total = g.LongCount(),
                Success = g.LongCount(x => x.StatusCode >= 200 && x.StatusCode < 300),
                Errors = g.LongCount(x => x.StatusCode >= 400),
                AvgLatencyMs = g.Average(x => (double)x.ResponseTimeMs),
            })
            .ToListAsync(ct);

        return raw
            .Select(r => new ApiKeyUsageDayAggregate(
                r.ApiKeyId,
                new DateOnly(r.Year, r.Month, r.Day),
                r.Total,
                r.Success,
                r.Errors,
                Math.Round(r.AvgLatencyMs, 2)
            ))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, long>> GetNonBlockedUsageCountsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> keyIds,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    )
    {
        if (keyIds.Count == 0)
            return new Dictionary<Guid, long>();

        return await db
            .ApiKeyUsageLogs.AsNoTracking()
            .Where(l =>
                l.TenantId == tenantId
                && keyIds.Contains(l.ApiKeyId)
                && l.RequestedAt >= startUtc
                && l.RequestedAt < endUtcExclusive
                && l.StatusCode != 429
            )
            .GroupBy(l => l.ApiKeyId)
            .Select(g => new { ApiKeyId = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.ApiKeyId, x => x.Count, ct);
    }

    /// <inheritdoc />
    public async Task<ApiKey?> GetKeyByIdAsync(
        Guid tenantId,
        Guid keyId,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeys.AsNoTracking()
            .FirstOrDefaultAsync(k => !k.IsDeleted && k.TenantId == tenantId && k.Id == keyId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyUsageLog>> GetRecentUsageLogsAsync(
        Guid tenantId,
        Guid keyId,
        int take,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeyUsageLogs.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.ApiKeyId == keyId)
            .OrderByDescending(l => l.RequestedAt)
            .Take(take)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyScopeChangeLog>> GetScopeChangesAsync(
        Guid tenantId,
        Guid keyId,
        int take,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeyScopeChangeLogs.AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.ApiKeyId == keyId)
            .OrderByDescending(s => s.ChangedAt)
            .Take(take)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<long> GetNonBlockedUsageCountAsync(
        Guid tenantId,
        Guid keyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeyUsageLogs.AsNoTracking()
            .Where(l =>
                l.TenantId == tenantId
                && l.ApiKeyId == keyId
                && l.RequestedAt >= startUtc
                && l.RequestedAt < endUtcExclusive
                && l.StatusCode != 429
            )
            .LongCountAsync(ct);

    /// <inheritdoc />
    public async Task<long> GetBlockedUsageCountAsync(
        Guid tenantId,
        Guid keyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeyUsageLogs.AsNoTracking()
            .Where(l =>
                l.TenantId == tenantId
                && l.ApiKeyId == keyId
                && l.RequestedAt >= startUtc
                && l.RequestedAt < endUtcExclusive
                && l.StatusCode == 429
            )
            .LongCountAsync(ct);
}
