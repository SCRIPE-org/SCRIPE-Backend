// FILE-EXCEPTION: file length

using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// TenantSubscription repository implementation.
/// </summary>
public class SubscriptionRepository : Repository<TenantSubscription, Guid>, ISubscriptionRepository
{
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="SubscriptionRepository"/>.
    /// </summary>
    /// <param name="context">Entitlements database context.</param>
    /// <param name="tenantInfoResolver">Optional cross-module resolver used to exclude internal tenants from commercial subscription metrics.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope used to lift ambient EF tenant filters strictly under authorized cross-tenant scopes.</param>
    public SubscriptionRepository(
        EntitlementsDbContext context,
        ITenantInfoResolver? tenantInfoResolver = null,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _tenantInfoResolver = tenantInfoResolver;
        _rlsElevation = rlsElevation;
    }

    public override async Task<TenantSubscription?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        var isElevated =
            _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob
                or RlsElevationReason.PreAuthLookup;

        var query = isElevated ? DbSet.IgnoreQueryFilters() : DbSet;
        return await query.Where(s => !s.IsDeleted).FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    private async Task<List<Guid>> GetInternalIdsListAsync(CancellationToken ct)
    {
        if (_tenantInfoResolver == null)
            return [];

        var ids = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        return ids.Count == 0 ? [] : ids.ToList();
    }

    private async Task<IQueryable<TenantSubscription>> CommercialSubscriptionsQueryAsync(
        CancellationToken ct
    )
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = AsNoTrackingIgnoreFilters()
            .Where(s =>
                !s.IsDeleted && (s.Edition == null || s.Edition.Scope != EditionScope.Internal)
            );

        if (internalIds.Count > 0)
            query = query.Where(s => !internalIds.Contains(s.TenantId));

        return query;
    }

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
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        return await baseQuery
            .Include(s => s.Edition)
            .Where(s =>
                s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing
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
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        return await baseQuery
            .Include(s => s.Edition)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantSubscription>> GetCommercialSubscriptionsPagedAsync(
        string? statusFilter,
        string? typeFilter,
        string? editionFilter,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        int? expiringInDays,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 1_000);

        var query = await CommercialSubscriptionsQueryAsync(ct);

        if (
            !string.IsNullOrWhiteSpace(statusFilter)
            && !statusFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (
                !Enum.TryParse<SubscriptionStatus>(
                    statusFilter.Trim(),
                    ignoreCase: true,
                    out var parsedStatus
                )
            )
            {
                return [];
            }

            query = query.Where(s => s.Status == parsedStatus);
        }

        if (
            !string.IsNullOrWhiteSpace(typeFilter)
            && !typeFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (
                !Enum.TryParse<SubscriptionType>(
                    typeFilter.Trim(),
                    ignoreCase: true,
                    out var parsedType
                )
            )
            {
                return [];
            }

            query = query.Where(s => s.Type == parsedType);
        }

        if (
            !string.IsNullOrWhiteSpace(editionFilter)
            && !editionFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
        )
        {
            var editionLower = editionFilter.Trim().ToLowerInvariant();
            query = query.Where(s => s.Edition != null && s.Edition.Name.ToLower() == editionLower);
        }

        if (dateFromUtc.HasValue)
        {
            var from = dateFromUtc.Value.Date;
            query = query.Where(s => s.CreatedAt >= from);
        }

        if (dateToUtc.HasValue)
        {
            var to = dateToUtc.Value.Date.AddDays(1);
            query = query.Where(s => s.CreatedAt < to);
        }

        if (expiringInDays is > 0)
        {
            var now = DateTime.UtcNow;
            var cutoff = now.AddDays(expiringInDays.Value);
            query = query.Where(s =>
                s.EndDate.HasValue && s.EndDate.Value >= now && s.EndDate.Value <= cutoff
            );
        }

        return await query
            .Include(s => s.Edition)
            .OrderByDescending(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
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
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        return await baseQuery.CountAsync(
            s =>
                s.Status == SubscriptionStatus.Active
                && s.IsActive
                && (!tenantId.HasValue || s.TenantId == tenantId.Value),
            ct
        );
    }

    /// <inheritdoc />
    public async Task<int> CountTrialingAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        return await baseQuery.CountAsync(
            s =>
                s.Status == SubscriptionStatus.Trialing
                && s.IsActive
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
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        return await baseQuery.CountAsync(
            s =>
                s.Status == SubscriptionStatus.Canceled
                && s.ModifiedAt >= since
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
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);

        // SQL-level aggregation: Monthly at face value + Yearly / 12
        var monthlySum = await baseQuery
            .Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.IsActive
                && s.Type == SubscriptionType.Monthly
                && (!tenantId.HasValue || s.TenantId == tenantId.Value)
            )
            .SumAsync(s => s.TotalAmount, ct);

        var yearlySum = await baseQuery
            .Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.IsActive
                && s.Type == SubscriptionType.Yearly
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
        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        var groups = await baseQuery
            .Where(s => s.Status == SubscriptionStatus.Active && s.IsActive)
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

        var baseQuery = await CommercialSubscriptionsQueryAsync(ct);
        var groups = await baseQuery
            .Where(s => s.StartDate >= cutoff)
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

    /// <inheritdoc />
    public void Detach(TenantSubscription entity)
    {
        var entry = Context.Entry(entity);
        if (entry.State != EntityState.Detached)
        {
            entry.State = EntityState.Detached;
        }
    }
}
