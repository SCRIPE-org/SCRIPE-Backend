// FILE-EXCEPTION: file length

using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// TenantSubscription repository implementation.
/// </summary>
public class SubscriptionRepository : Repository<TenantSubscription, Guid>, ISubscriptionRepository
{
    public SubscriptionRepository(EntitlementsDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<TenantSubscription?> GetActiveBaseAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
                .ThenInclude(e => e.FallbackEdition)
            .Include(s => s.Edition)
                .ThenInclude(e => e.Features)
                    .ThenInclude(ef => ef.Feature)
            .Include(s => s.DowngradedFromEdition)
            .FirstOrDefaultAsync(
                s =>
                    s.TenantId == tenantId
                    && (
                        s.Type == SubscriptionType.Lifetime
                        || s.Type == SubscriptionType.Monthly
                        || s.Type == SubscriptionType.Yearly
                        || s.Type == SubscriptionType.Trial
                        || s.Type == SubscriptionType.Free
                    )
                    // B4: include Trialing so handlers can find trial subscriptions
                    && (
                        s.Status == SubscriptionStatus.Active
                        || s.Status == SubscriptionStatus.Trialing
                    )
                    && !s.IsDeleted,
                ct
            );
    }

    /// <inheritdoc />
    public async Task<TenantSubscription?> GetPendingPaymentBaseAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        // Tracked — caller will modify Status to Canceled
        return await DbSet
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                s =>
                    s.TenantId == tenantId
                    && s.Status == SubscriptionStatus.PendingPayment
                    && (
                        s.Type == SubscriptionType.Lifetime
                        || s.Type == SubscriptionType.Monthly
                        || s.Type == SubscriptionType.Yearly
                        || s.Type == SubscriptionType.Trial
                        || s.Type == SubscriptionType.Free
                    )
                    && !s.IsDeleted,
                ct
            );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetActiveForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
                .ThenInclude(e => e.FallbackEdition)
            .Include(s => s.Edition)
                .ThenInclude(e => e.Features)
                    .ThenInclude(ef => ef.Feature)
            .Include(s => s.DowngradedFromEdition)
            .Where(s =>
                s.TenantId == tenantId
                && (
                    s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing
                )
                && !s.IsDeleted
            )
            .OrderBy(s => s.Type) // Base first, then Trial, then AddOn
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetAllForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
                .ThenInclude(e => e.FallbackEdition)
            .Include(s => s.DowngradedFromEdition)
            .Where(s => s.TenantId == tenantId && !s.IsDeleted)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetExpiredSubscriptionsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        // Tracked — reconciliation job needs to modify these
        return await DbSet
            .IgnoreQueryFilters()
            .Include(s => s.Edition)
                .ThenInclude(e => e.FallbackEdition)
            .Where(s =>
                !s.IsDeleted
                && (
                    (
                        s.Status == SubscriptionStatus.Trialing
                        && s.TrialEndsAt.HasValue
                        && s.TrialEndsAt.Value <= asOfUtc
                    )
                    || (
                        s.Status == SubscriptionStatus.Active
                        && s.EndDate.HasValue
                        && s.EndDate.Value <= asOfUtc
                    )
                )
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetExpiredGracePeriodsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        // Tracked — reconciliation job needs to modify these
        return await DbSet
            .IgnoreQueryFilters()
            .Include(s => s.Edition)
                .ThenInclude(e => e.FallbackEdition)
            .Where(s =>
                // E3: include Suspended so reconciliation handles suspended subs whose grace expired
                (
                    s.Status == SubscriptionStatus.Active
                    || s.Status == SubscriptionStatus.Trialing
                    || s.Status == SubscriptionStatus.Suspended
                )
                && s.GracePeriodEndsAt.HasValue
                && s.GracePeriodEndsAt.Value <= asOfUtc
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetTrialSubscriptionsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s => s.Status == SubscriptionStatus.Trialing && !s.IsDeleted)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetExpiredTrialSubscriptionsAsync(
        DateTime expiredAfter,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s =>
                s.Type == SubscriptionType.Trial
                && s.Status != SubscriptionStatus.Trialing
                && s.TrialEndsAt.HasValue
                && s.TrialEndsAt.Value >= expiredAfter
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetActiveSubscriptionsByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
                .ThenInclude(e => e.Features)
                    .ThenInclude(ef => ef.Feature)
            .Where(s =>
                s.EditionId == editionId
                && (
                    s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing
                )
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetActiveBaseForTenantsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        var ids = tenantIds.ToList();
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s =>
                ids.Contains(s.TenantId)
                && (
                    s.Type == SubscriptionType.Lifetime
                    || s.Type == SubscriptionType.Monthly
                    || s.Type == SubscriptionType.Yearly
                    || s.Type == SubscriptionType.Trial
                    || s.Type == SubscriptionType.Free
                )
                && (
                    s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing
                )
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetAllActiveAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s =>
                (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetActiveByTenantIdsAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds is null || tenantIds.Count == 0)
            return Array.Empty<TenantSubscription>();

        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s =>
                tenantIds.Contains(s.TenantId)
                && (
                    s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing
                )
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetAllSubscriptionsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s => !s.IsDeleted)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<TenantSubscription?> GetByGatewaySubscriptionIdAsync(
        string gatewaySubscriptionId,
        CancellationToken ct = default
    )
    {
        // No AsNoTracking — webhook handlers modify the returned subscription
        return await DbSet
            .IgnoreQueryFilters()
            .Where(s => !s.IsDeleted)
            .Include(s => s.Edition)
            .FirstOrDefaultAsync(s => s.GatewaySubscriptionId == gatewaySubscriptionId, ct);
    }

    /// <inheritdoc />
    public async Task<int> CountActiveAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .CountAsync(
                s =>
                    s.Status == SubscriptionStatus.Active
                    && s.IsActive
                    && !s.IsDeleted
                    && (!tenantId.HasValue || s.TenantId == tenantId.Value),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<int> CountTrialingAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .CountAsync(
                s =>
                    s.Status == SubscriptionStatus.Trialing
                    && s.IsActive
                    && !s.IsDeleted
                    && (!tenantId.HasValue || s.TenantId == tenantId.Value),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<int> CountCancelledSinceAsync(
        DateTime since,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .CountAsync(
                s =>
                    s.Status == SubscriptionStatus.Canceled
                    && s.ModifiedAt >= since
                    && !s.IsDeleted
                    && (!tenantId.HasValue || s.TenantId == tenantId.Value),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<decimal> ComputeMrrAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        // SQL-level aggregation: Monthly at face value + Yearly / 12
        var monthlySum = await AsNoTrackingIgnoreFilters()
            .Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.IsActive
                && s.Type == SubscriptionType.Monthly
                && !s.IsDeleted
                && (!tenantId.HasValue || s.TenantId == tenantId.Value)
            )
            .SumAsync(s => s.TotalAmount, ct);

        var yearlySum = await AsNoTrackingIgnoreFilters()
            .Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.IsActive
                && s.Type == SubscriptionType.Yearly
                && !s.IsDeleted
                && (!tenantId.HasValue || s.TenantId == tenantId.Value)
            )
            .SumAsync(s => s.TotalAmount, ct);

        return monthlySum + Math.Round(yearlySum / 12m, 2);
    }

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<(Guid EditionId, int Count, decimal Revenue)>
    > GetEditionBreakdownAsync(CancellationToken ct = default)
    {
        var groups = await AsNoTrackingIgnoreFilters()
            .Where(s => s.Status == SubscriptionStatus.Active && s.IsActive && !s.IsDeleted)
            .GroupBy(s => s.EditionId)
            .Select(g => new
            {
                EditionId = g.Key,
                Count = g.Count(),
                Revenue = g.Sum(s => s.TotalAmount),
            })
            .OrderByDescending(g => g.Count)
            .ToListAsync(ct);

        return groups.Select(g => (g.EditionId, g.Count, g.Revenue)).ToList();
    }

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<(DateTime Month, int Count)>
    > GetMonthlyNewSubscriptionCountsAsync(int months, CancellationToken ct = default)
    {
        var cutoff = new DateTime(
            DateTime.UtcNow.Year,
            DateTime.UtcNow.Month,
            1,
            0,
            0,
            0,
            DateTimeKind.Utc
        ).AddMonths(-(months - 1));

        var groups = await AsNoTrackingIgnoreFilters()
            .Where(s => s.StartDate >= cutoff && !s.IsDeleted)
            .GroupBy(s => new { s.StartDate.Year, s.StartDate.Month })
            .Select(g => new
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                Count = g.Count(),
            })
            .OrderBy(g => g.Year)
            .ThenBy(g => g.Month)
            .ToListAsync(ct);

        return groups
            .Select(g => (new DateTime(g.Year, g.Month, 1, 0, 0, 0, DateTimeKind.Utc), g.Count))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetPastDueSubscriptionsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(s => s.Edition)
            .Where(s => s.Status == SubscriptionStatus.PastDue && !s.IsDeleted)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<TenantSubscription?> GetPaymobSubscriptionForRenewalAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    )
    {
        return DbSet
            .IgnoreQueryFilters()
            .Include(s => s.Edition)
            .FirstOrDefaultAsync(s => s.Id == subscriptionId && !s.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetPaymobSubscriptionsDueForRenewalAsync(
        DateTime renewalWindowEnd,
        CancellationToken ct = default
    )
    {
        // Tracked — job modifies EndDate and Status on success/failure
        return await DbSet
            .IgnoreQueryFilters()
            .Where(s =>
                !s.IsDeleted
                && s.Status == SubscriptionStatus.Active
                && s.PaymentGateway == Core.Domain.Enums.PaymentGatewayType.Paymob
                && (s.Type == SubscriptionType.Monthly || s.Type == SubscriptionType.Yearly)
                && s.TotalAmount > 0
                && s.GatewayCustomerId != null
                && // Has saved card token
                s.EndDate.HasValue
                && s.EndDate.Value <= renewalWindowEnd
            )
            .ToListAsync(ct);
    }
}
