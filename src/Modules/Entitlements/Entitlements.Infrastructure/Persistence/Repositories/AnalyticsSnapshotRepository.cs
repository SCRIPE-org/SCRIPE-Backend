using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for AnalyticsSnapshot — pre-computed monthly analytics.
/// All read queries use AsNoTracking for performance.
/// </summary>
public class AnalyticsSnapshotRepository : IAnalyticsSnapshotRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="AnalyticsSnapshotRepository"/>.
    /// </summary>
    /// <param name="db">Entitlements database context.</param>
    /// <param name="tenantInfoResolver">Optional cross-module resolver used to exclude internal tenants from platform aggregates.</param>
    public AnalyticsSnapshotRepository(
        EntitlementsDbContext db,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _db = db;
        _tenantInfoResolver = tenantInfoResolver;
    }

    private async Task<List<Guid>> GetInternalIdsListAsync(CancellationToken ct)
    {
        if (_tenantInfoResolver == null)
            return [];

        var ids = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        return ids.Count == 0 ? [] : ids.ToList();
    }

    public async Task<IReadOnlyList<AnalyticsSnapshot>> GetByTenantAsync(
        Guid tenantId,
        DateTime from,
        DateTime to,
        CancellationToken ct = default
    )
    {
        return await _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.TenantId == tenantId && s.Month >= from && s.Month <= to)
            .OrderBy(s => s.Month)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AnalyticsSnapshot>> GetPlatformAggregatesAsync(
        DateTime from,
        DateTime to,
        CancellationToken ct = default
    )
    {
        return await _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                !s.IsDeleted && s.TenantId == Guid.Empty && s.Month >= from && s.Month <= to
            )
            .OrderBy(s => s.Month)
            .ToListAsync(ct);
    }

    public async Task<AnalyticsSnapshot?> GetLatestForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.TenantId == tenantId)
            .OrderByDescending(s => s.Month)
            .FirstOrDefaultAsync(ct);
    }

    public async Task UpsertAsync(AnalyticsSnapshot snapshot, CancellationToken ct = default)
    {
        var existing = await _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                s => s.TenantId == snapshot.TenantId && s.Month == snapshot.Month,
                ct
            );

        if (existing != null)
        {
            // Update all fields
            existing.MrrStart = snapshot.MrrStart;
            existing.MrrEnd = snapshot.MrrEnd;
            existing.MrrNew = snapshot.MrrNew;
            existing.MrrExpansion = snapshot.MrrExpansion;
            existing.MrrContraction = snapshot.MrrContraction;
            existing.MrrChurn = snapshot.MrrChurn;
            existing.MrrReactivation = snapshot.MrrReactivation;
            existing.ActiveSubscriptions = snapshot.ActiveSubscriptions;
            existing.NewSubscriptions = snapshot.NewSubscriptions;
            existing.ChurnedSubscriptions = snapshot.ChurnedSubscriptions;
            existing.TrialSubscriptions = snapshot.TrialSubscriptions;
            existing.TrialConversions = snapshot.TrialConversions;
            existing.TotalRevenue = snapshot.TotalRevenue;
            existing.Arpu = snapshot.Arpu;
            existing.Currency = snapshot.Currency;
            existing.AdminLoginCount = snapshot.AdminLoginCount;
            existing.UserLoginCount = snapshot.UserLoginCount;
            existing.ActiveUserCount = snapshot.ActiveUserCount;
            existing.TotalUserCount = snapshot.TotalUserCount;
            existing.ApiCallCount = snapshot.ApiCallCount;
            existing.HealthScore = snapshot.HealthScore;
            existing.PreviousHealthScore = snapshot.PreviousHealthScore;
            existing.AtRiskNotified = snapshot.AtRiskNotified;
        }
        else
        {
            await _db.AnalyticsSnapshots.AddAsync(snapshot, ct);
        }
    }

    public async Task UpsertBatchAsync(
        IEnumerable<AnalyticsSnapshot> snapshots,
        CancellationToken ct = default
    )
    {
        var list = snapshots.ToList();
        if (list.Count == 0)
            return;

        // Batch-load all existing snapshots in ONE query instead of N+1
        var tenantIds = list.Select(s => s.TenantId).Distinct().ToList();
        var monthRange = (Min: list.Min(s => s.Month), Max: list.Max(s => s.Month));

        var existingMap = await _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .Where(s =>
                tenantIds.Contains(s.TenantId)
                && s.Month >= monthRange.Min
                && s.Month <= monthRange.Max
            )
            .ToDictionaryAsync(s => (s.TenantId, s.Month), ct);

        foreach (var snapshot in list)
        {
            var key = (snapshot.TenantId, snapshot.Month);
            if (existingMap.TryGetValue(key, out var existing))
            {
                // Update all fields on tracked entity
                existing.MrrStart = snapshot.MrrStart;
                existing.MrrEnd = snapshot.MrrEnd;
                existing.MrrNew = snapshot.MrrNew;
                existing.MrrExpansion = snapshot.MrrExpansion;
                existing.MrrContraction = snapshot.MrrContraction;
                existing.MrrChurn = snapshot.MrrChurn;
                existing.MrrReactivation = snapshot.MrrReactivation;
                existing.ActiveSubscriptions = snapshot.ActiveSubscriptions;
                existing.NewSubscriptions = snapshot.NewSubscriptions;
                existing.ChurnedSubscriptions = snapshot.ChurnedSubscriptions;
                existing.TrialSubscriptions = snapshot.TrialSubscriptions;
                existing.TrialConversions = snapshot.TrialConversions;
                existing.TotalRevenue = snapshot.TotalRevenue;
                existing.Arpu = snapshot.Arpu;
                existing.Currency = snapshot.Currency;
                existing.AdminLoginCount = snapshot.AdminLoginCount;
                existing.UserLoginCount = snapshot.UserLoginCount;
                existing.ActiveUserCount = snapshot.ActiveUserCount;
                existing.TotalUserCount = snapshot.TotalUserCount;
                existing.ApiCallCount = snapshot.ApiCallCount;
                existing.HealthScore = snapshot.HealthScore;
                existing.PreviousHealthScore = snapshot.PreviousHealthScore;
                existing.AtRiskNotified = snapshot.AtRiskNotified;
            }
            else
            {
                await _db.AnalyticsSnapshots.AddAsync(snapshot, ct);
            }
        }
    }

    public async Task<IReadOnlyList<AnalyticsSnapshot>> GetCohortDataAsync(
        DateTime cohortStart,
        DateTime cohortEnd,
        CancellationToken ct = default
    )
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                !s.IsDeleted
                && s.TenantId != Guid.Empty
                && s.Month >= cohortStart
                && s.Month <= cohortEnd
            );

        if (internalIds.Count > 0)
            query = query.Where(s => !internalIds.Contains(s.TenantId));

        return await query
            .OrderBy(s => s.TenantId)
            .ThenBy(s => s.Month)
            .ToListAsync(ct);
    }

    public async Task<(
        IReadOnlyList<AnalyticsSnapshot> Items,
        int TotalCount
    )> GetLatestSnapshotsPagedAsync(
        int page,
        int pageSize,
        string? sortBy,
        bool sortDesc,
        decimal? minHealthScore,
        decimal? maxHealthScore,
        CancellationToken ct = default
    )
    {
        var internalIds = await GetInternalIdsListAsync(ct);

        var latestBaseQuery = _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.TenantId != Guid.Empty);
        if (internalIds.Count > 0)
            latestBaseQuery = latestBaseQuery.Where(s => !internalIds.Contains(s.TenantId));

        // Find the latest month that has commercial customer data
        var latestMonth = await latestBaseQuery.MaxAsync(s => (DateTime?)s.Month, ct);

        if (latestMonth == null)
            return (Array.Empty<AnalyticsSnapshot>(), 0);

        var query = latestBaseQuery.Where(s => s.Month == latestMonth.Value);

        // Health score filter
        if (minHealthScore.HasValue)
            query = query.Where(s => s.HealthScore >= minHealthScore.Value);
        if (maxHealthScore.HasValue)
            query = query.Where(s => s.HealthScore <= maxHealthScore.Value);

        var totalCount = await query.CountAsync(ct);

        // Sorting
        query = sortBy?.ToLowerInvariant() switch
        {
            "healthscore" => sortDesc
                ? query.OrderByDescending(s => s.HealthScore)
                : query.OrderBy(s => s.HealthScore),
            "mrr" or "mrrend" => sortDesc
                ? query.OrderByDescending(s => s.MrrEnd)
                : query.OrderBy(s => s.MrrEnd),
            "revenue" => sortDesc
                ? query.OrderByDescending(s => s.TotalRevenue)
                : query.OrderBy(s => s.TotalRevenue),
            "activesubscriptions" => sortDesc
                ? query.OrderByDescending(s => s.ActiveSubscriptions)
                : query.OrderBy(s => s.ActiveSubscriptions),
            _ => sortDesc
                ? query.OrderByDescending(s => s.HealthScore)
                : query.OrderBy(s => s.HealthScore),
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Guid>> GetTrackedTenantIdsAsync(CancellationToken ct = default)
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.TenantId != Guid.Empty);

        if (internalIds.Count > 0)
            query = query.Where(s => !internalIds.Contains(s.TenantId));

        return await query
            .Select(s => s.TenantId)
            .Distinct()
            .ToListAsync(ct);
    }

    public async Task<int> DeleteOlderThanAsync(DateTime cutoff, CancellationToken ct = default)
    {
        // Use bulk delete — no entity loading, single SQL DELETE statement
        return await _db
            .AnalyticsSnapshots.IgnoreQueryFilters()
            .Where(s => s.Month < cutoff)
            .ExecuteDeleteAsync(ct);
    }
}
