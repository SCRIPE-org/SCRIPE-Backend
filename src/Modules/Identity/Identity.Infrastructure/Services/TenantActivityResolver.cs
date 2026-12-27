using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implementation of ITenantActivityResolver using Identity's database context.
/// Counts tenant login events and registered customer accounts.
///
/// Same cross-module pattern as TenantInfoResolver: Identity.Infrastructure owns the data,
/// Core.Application defines the abstraction, Entitlements consumes it.
///
/// All queries use AsNoTracking + SQL aggregates for performance.
/// </summary>
public sealed class TenantActivityResolver : ITenantActivityResolver
{
    private readonly IdentityDbContext _db;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantActivityResolver"/>.
    /// </summary>
    public TenantActivityResolver(IdentityDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<TenantActivityInfo> GetActivityAsync(
        Guid tenantId,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    )
    {
        var batch = await GetActivityBatchAsync(
            new[] { tenantId },
            from,
            endDate,
            cancellationToken
        );
        return batch.GetValueOrDefault(tenantId, TenantActivityInfo.Empty);
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, TenantActivityInfo>> GetActivityBatchAsync(
        IEnumerable<Guid> tenantIds,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    )
    {
        var ids = tenantIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, TenantActivityInfo>();

        var result = new Dictionary<Guid, TenantActivityInfo>();

        // ── Operational user login counts (per tenant) ──
        var userLogins = await _db
            .AuditLogs.AsNoTracking()
            .Where(a =>
                a.TenantId.HasValue
                && ids.Contains(a.TenantId.Value)
                && a.Timestamp >= from
                && a.Timestamp < endDate
                && a.EventType == "Login"
                && a.IsOperationalUser
            )
            .GroupBy(a => a.TenantId!.Value)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // ── Customer account login counts (per tenant) ──
        var customerLogins = await _db
            .AuditLogs.AsNoTracking()
            .Where(a =>
                a.TenantId.HasValue
                && ids.Contains(a.TenantId.Value)
                && a.Timestamp >= from
                && a.Timestamp < endDate
                && a.EventType == "Login"
                && !a.IsOperationalUser
            )
            .GroupBy(a => a.TenantId!.Value)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // ── Distinct login IDs across both account families (per tenant) ──
        var activeLoginIds = await _db
            .AuditLogs.AsNoTracking()
            .Where(a =>
                a.TenantId.HasValue
                && ids.Contains(a.TenantId.Value)
                && a.Timestamp >= from
                && a.Timestamp < endDate
                && a.EventType == "Login"
                && a.UserId.HasValue
            )
            .GroupBy(a => a.TenantId!.Value)
            .Select(g => new
            {
                TenantId = g.Key,
                Count = g.Select(a => a.UserId).Distinct().Count(),
            })
            .ToListAsync(cancellationToken);

        // ── Registered customer accounts per tenant ──
        var totalCustomerAccounts = await _db
            .CustomerAccounts.AsNoTracking()
            .Where(u => !u.IsDeleted && ids.Contains(u.TenantId))
            .GroupBy(u => u.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // ── Total API calls (all audit events, not just logins) ──
        var apiCalls = await _db
            .AuditLogs.AsNoTracking()
            .Where(a =>
                a.TenantId.HasValue
                && ids.Contains(a.TenantId.Value)
                && a.Timestamp >= from
                && a.Timestamp < endDate
                && a.EventType == "Request"
            )
            .GroupBy(a => a.TenantId!.Value)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // ── Merge into result ──
        var userMap = userLogins.ToDictionary(x => x.TenantId, x => x.Count);
        var customerMap = customerLogins.ToDictionary(x => x.TenantId, x => x.Count);
        var activeMap = activeLoginIds.ToDictionary(x => x.TenantId, x => x.Count);
        var totalMap = totalCustomerAccounts.ToDictionary(x => x.TenantId, x => x.Count);
        var apiMap = apiCalls.ToDictionary(x => x.TenantId, x => x.Count);

        foreach (var id in ids)
        {
            result[id] = new TenantActivityInfo(
                UserLoginCount: userMap.GetValueOrDefault(id, 0),
                CustomerAccountLoginCount: customerMap.GetValueOrDefault(id, 0),
                ActiveUserCount: activeMap.GetValueOrDefault(id, 0),
                TotalUserCount: totalMap.GetValueOrDefault(id, 0),
                ApiCallCount: apiMap.GetValueOrDefault(id, 0)
            );
        }

        return result;
    }
}
