using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IApiKeyReadRepository"/>.
/// </summary>
public sealed class ApiKeyReadRepository(IntegrationsDbContext db) : IApiKeyReadRepository
{
    /// <inheritdoc />
    public async Task<(IReadOnlyList<ApiKey> Items, int TotalCount)> GetPagedByTenantAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = db
            .ApiKeys.AsNoTracking()
            .Where(x => !x.IsDeleted && x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAt);

        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, total);
    }

    /// <inheritdoc />
    public async Task<ApiKey?> GetByIdWithScopeChangesAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeys.AsNoTracking()
            .Include(k => k.ScopeChangeLogs)
            .FirstOrDefaultAsync(k => !k.IsDeleted && k.Id == id, ct);

    /// <inheritdoc />
    public async Task<ApiKey?> GetByIdWithDailyStatsAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeys.AsNoTracking()
            .Include(k => k.DailyStats)
            .FirstOrDefaultAsync(k => !k.IsDeleted && k.Id == id, ct);

    /// <inheritdoc />
    public async Task<long> CountUsageInRangeAsync(
        Guid apiKeyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeys.AsNoTracking()
            .Where(k => !k.IsDeleted && k.Id == apiKeyId)
            .SelectMany(k => k.UsageLogs)
            .Where(l => l.RequestedAt >= startUtc && l.RequestedAt < endUtcExclusive)
            .CountAsync(ct);

    /// <inheritdoc />
    public async Task<long> CountNonBlockedUsageInRangeAsync(
        Guid apiKeyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeys.AsNoTracking()
            .Where(k => !k.IsDeleted && k.Id == apiKeyId)
            .SelectMany(k => k.UsageLogs)
            .Where(l =>
                l.RequestedAt >= startUtc
                && l.RequestedAt < endUtcExclusive
                && l.StatusCode != 429
            )
            .CountAsync(ct);

    /// <inheritdoc />
    public async Task<long> CountBlockedUsageAsync(Guid apiKeyId, CancellationToken ct = default) =>
        await db
            .ApiKeys.AsNoTracking()
            .Where(k => !k.IsDeleted && k.Id == apiKeyId)
            .SelectMany(k => k.UsageLogs)
            .Where(l => l.StatusCode == 429)
            .CountAsync(ct);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<ApiKeyUsageLog> Items, int TotalCount)> GetUsageLogsPagedAsync(
        Guid apiKeyId,
        string? endpointFilter,
        string? methodFilter,
        int? statusCodeFilter,
        DateTime? startDate,
        DateTime? endDate,
        string? sortBy,
        bool sortDesc,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = db.ApiKeyUsageLogs.Where(l => l.ApiKeyId == apiKeyId).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(endpointFilter))
            query = query.Where(l => l.Endpoint.Contains(endpointFilter));
        if (!string.IsNullOrWhiteSpace(methodFilter))
            query = query.Where(l => l.Method == methodFilter.ToUpper());
        if (statusCodeFilter.HasValue)
            query = query.Where(l => l.StatusCode == statusCodeFilter.Value);
        if (startDate.HasValue)
            query = query.Where(l => l.RequestedAt >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(l => l.RequestedAt <= endDate.Value);

        var totalCount = await query.CountAsync(ct);

        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            query = sortBy.ToLower() switch
            {
                "endpoint" => sortDesc
                    ? query.OrderByDescending(l => l.Endpoint)
                    : query.OrderBy(l => l.Endpoint),
                "method" => sortDesc
                    ? query.OrderByDescending(l => l.Method)
                    : query.OrderBy(l => l.Method),
                "status" or "statuscode" => sortDesc
                    ? query.OrderByDescending(l => l.StatusCode)
                    : query.OrderBy(l => l.StatusCode),
                "latency" or "responsetimems" => sortDesc
                    ? query.OrderByDescending(l => l.ResponseTimeMs)
                    : query.OrderBy(l => l.ResponseTimeMs),
                "ipaddress" => sortDesc
                    ? query.OrderByDescending(l => l.IpAddress)
                    : query.OrderBy(l => l.IpAddress),
                _ => sortDesc
                    ? query.OrderByDescending(l => l.RequestedAt)
                    : query.OrderBy(l => l.RequestedAt),
            };
        }
        else
        {
            query = query.OrderByDescending(l => l.RequestedAt);
        }

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, totalCount);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyUsageLog>> GetUsageLogsInRangeAsync(
        Guid apiKeyId,
        DateTime startDate,
        DateTime endDate,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeyUsageLogs.AsNoTracking()
            .Where(l =>
                l.ApiKeyId == apiKeyId && l.RequestedAt >= startDate && l.RequestedAt <= endDate
            )
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyDailyStats>> GetDailyStatsInRangeAsync(
        Guid apiKeyId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    ) =>
        await db
            .ApiKeyDailyStats.AsNoTracking()
            .Where(s => s.ApiKeyId == apiKeyId && s.Date >= startDate && s.Date <= endDate)
            .OrderBy(s => s.Date)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyUsageLog>> GetAllUsageLogsForKeyAsync(
        Guid apiKeyId,
        CancellationToken ct = default
    ) => await db.ApiKeyUsageLogs.Where(l => l.ApiKeyId == apiKeyId).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyDailyStats>> GetAllDailyStatsForKeyAsync(
        Guid apiKeyId,
        CancellationToken ct = default
    ) => await db.ApiKeyDailyStats.Where(s => s.ApiKeyId == apiKeyId).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyScopeChangeLog>> GetAllScopeChangesForKeyAsync(
        Guid apiKeyId,
        CancellationToken ct = default
    ) => await db.ApiKeyScopeChangeLogs.Where(s => s.ApiKeyId == apiKeyId).ToListAsync(ct);
}
