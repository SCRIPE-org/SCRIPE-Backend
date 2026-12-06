using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Platform Commission Repository component within the identity, billing, or system layers.
/// </summary>
public class PlatformCommissionRepository
    : Repository<PlatformCommission, Guid>,
        IPlatformCommissionRepository
{
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="PlatformCommissionRepository"/>.
    /// </summary>
    /// <param name="context">Entitlements database context.</param>
    /// <param name="tenantInfoResolver">Optional cross-module resolver used to exclude internal tenants from commission totals and payouts.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope used to lift ambient EF query filters strictly under authorized cross-tenant scopes.</param>
    public PlatformCommissionRepository(
        EntitlementsDbContext context,
        ITenantInfoResolver? tenantInfoResolver = null,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _tenantInfoResolver = tenantInfoResolver;
        _rlsElevation = rlsElevation;
    }

    private IQueryable<PlatformCommission> QueryNoTracking() =>
        _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob
            ? AsNoTrackingIgnoreFilters()
            : AsNoTracking();

    private async Task<List<Guid>> GetInternalIdsListAsync(CancellationToken ct)
    {
        if (_tenantInfoResolver == null)
            return [];

        var ids = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        return ids.Count == 0 ? [] : ids.ToList();
    }

    public async Task<PlatformCommission?> GetByPaymentIntentIdAsync(
        string paymentIntentId,
        CancellationToken ct = default
    )
    {
        return await QueryNoTracking()
            .FirstOrDefaultAsync(
                c => c.StripePaymentIntentId == paymentIntentId && !c.IsDeleted,
                ct
            );
    }

    public async Task<(
        IReadOnlyList<PlatformCommission> Items,
        int TotalCount
    )> GetByTenantIdPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CommissionStatus? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        var query = QueryNoTracking().Where(c => c.TenantId == tenantId && !c.IsDeleted);
        query = ApplyFilters(query, status, fromDate, toDate);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<PlatformCommission> Items, int TotalCount)> GetAllPagedAsync(
        int page,
        int pageSize,
        CommissionStatus? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = QueryNoTracking().Where(c => !c.IsDeleted);
        if (internalIds.Count > 0)
            query = query.Where(c => !internalIds.Contains(c.TenantId));
        query = ApplyFilters(query, status, fromDate, toDate);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(
        decimal TotalCommission,
        decimal TotalRefunded,
        int TotalCount
    )> GetTenantStatsAsync(Guid tenantId, CancellationToken ct = default)
    {
        var query = QueryNoTracking().Where(c => c.TenantId == tenantId && !c.IsDeleted);

        var totalCommission = await query
            .Where(c =>
                c.Status == CommissionStatus.Collected
                || c.Status == CommissionStatus.PartiallyRefunded
            )
            .SumAsync(c => c.CommissionAmount, ct);

        var totalRefunded = await query
            .Where(c => c.RefundedAmount.HasValue)
            .SumAsync(c => c.RefundedAmount!.Value, ct);

        var totalCount = await query.CountAsync(ct);

        return (totalCommission, totalRefunded, totalCount);
    }

    public async Task<(
        decimal TotalCommission,
        decimal TotalRefunded,
        decimal TotalPending,
        int TotalCount,
        int ActiveTenants
    )> GetPlatformStatsAsync(CancellationToken ct = default)
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = QueryNoTracking().Where(c => !c.IsDeleted);
        if (internalIds.Count > 0)
            query = query.Where(c => !internalIds.Contains(c.TenantId));

        var totalCommission = await query
            .Where(c =>
                c.Status == CommissionStatus.Collected
                || c.Status == CommissionStatus.PartiallyRefunded
            )
            .SumAsync(c => c.CommissionAmount, ct);

        var totalRefunded = await query
            .Where(c => c.RefundedAmount.HasValue)
            .SumAsync(c => c.RefundedAmount!.Value, ct);

        var totalPending = await query
            .Where(c => c.Status == CommissionStatus.Pending)
            .SumAsync(c => c.CommissionAmount, ct);

        var totalCount = await query.CountAsync(ct);

        var activeTenants = await query.Select(c => c.TenantId).Distinct().CountAsync(ct);

        return (totalCommission, totalRefunded, totalPending, totalCount, activeTenants);
    }

    public async Task<
        IReadOnlyList<(DateTime Date, decimal Amount, int Count)>
    > GetDailyTrendsAsync(int days, Guid? tenantId = null, CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = QueryNoTracking().Where(c => !c.IsDeleted && c.CreatedAt >= since);

        if (tenantId.HasValue)
        {
            query = query.Where(c => c.TenantId == tenantId.Value);
        }
        else
        {
            var internalIds = await GetInternalIdsListAsync(ct);
            if (internalIds.Count > 0)
                query = query.Where(c => !internalIds.Contains(c.TenantId));
        }

        var trends = await query
            .GroupBy(c => c.CreatedAt.Date)
            .Select(g => new
            {
                Date = g.Key,
                Amount = g.Sum(c => c.CommissionAmount),
                Count = g.Count(),
            })
            .OrderBy(g => g.Date)
            .ToListAsync(ct);

        return trends.Select(t => (t.Date, t.Amount, t.Count)).ToList();
    }

    public async Task<
        IReadOnlyList<(Guid TenantId, decimal TotalCommission, int TransactionCount)>
    > GetTopTenantsAsync(int top, DateTime? fromDate = null, CancellationToken ct = default)
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = QueryNoTracking().Where(c => !c.IsDeleted);
        if (internalIds.Count > 0)
            query = query.Where(c => !internalIds.Contains(c.TenantId));

        if (fromDate.HasValue)
            query = query.Where(c => c.CreatedAt >= fromDate.Value);

        var topTenants = await query
            .GroupBy(c => c.TenantId)
            .Select(g => new
            {
                TenantId = g.Key,
                TotalCommission = g.Sum(c => c.CommissionAmount),
                TransactionCount = g.Count(),
            })
            .OrderByDescending(g => g.TotalCommission)
            .Take(top)
            .ToListAsync(ct);

        return topTenants.Select(t => (t.TenantId, t.TotalCommission, t.TransactionCount)).ToList();
    }

    private static IQueryable<PlatformCommission> ApplyFilters(
        IQueryable<PlatformCommission> query,
        CommissionStatus? status,
        DateTime? fromDate,
        DateTime? toDate
    )
    {
        if (status.HasValue)
            query = query.Where(c => c.Status == status.Value);
        if (fromDate.HasValue)
            query = query.Where(c => c.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(c => c.CreatedAt <= toDate.Value);
        return query;
    }
}
