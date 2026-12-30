using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

using Entity = CustomerAccountSubscription;

/// <summary>
/// CustomerAccountSubscription repository implementation.
/// All queries are tenant-scoped and exclude soft-deleted rows.
/// </summary>
public sealed class CustomerAccountSubscriptionRepository
    : Repository<Entity, Guid>,
        ICustomerAccountSubscriptionRepository
{
    private readonly IRlsElevationScope? _rlsElevation;

    public CustomerAccountSubscriptionRepository(
        EntitlementsDbContext context,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _rlsElevation = rlsElevation;
    }

    public override async Task<Entity?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        // Only lift the ambient EF tenant filter during verified webhook or background job scopes
        // (e.g., Stripe Connect payment_intent.succeeded activating a PendingPayment CustomerAccountSubscription).
        var query = _rlsElevation?.CurrentReason
            is RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob
            ? DbSet.IgnoreQueryFilters()
            : DbSet;

        return await query.Where(s => !s.IsDeleted).FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CustomerAccountSubscriptionStatus? status = null,
        Guid? planId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(s => s.TenantPlan)
            .Where(s => s.TenantId == tenantId && !s.IsDeleted);

        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);

        if (planId.HasValue)
            query = query.Where(s => s.TenantPlanId == planId.Value);

        // Search by CustomerAccountId string match (callers pass encrypted; we match on raw)
        // In practice, search here is by plan name (JOIN applied via Include)
        if (!string.IsNullOrWhiteSpace(search))
        {
            // L-10: Use EF.Functions.Like for index-friendly, cross-DB case-insensitive search
            var pattern = $"%{search}%";
            query = query.Where(s =>
                s.TenantPlan != null && EF.Functions.Like(s.TenantPlan.Name, pattern)
            );
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<Entity?> GetActiveForCustomerAccountAsync(
        Guid customerAccountId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.TenantPlan)
            .FirstOrDefaultAsync(
                s =>
                    s.CustomerAccountId == customerAccountId
                    && s.TenantId == tenantId
                    && !s.IsDeleted
                    && (
                        s.Status == CustomerAccountSubscriptionStatus.Active
                        || s.Status == CustomerAccountSubscriptionStatus.Trial
                        || s.Status == CustomerAccountSubscriptionStatus.Free
                    ),
                ct
            );
    }

    public async Task<IReadOnlyList<Entity>> GetAllForCustomerAccountAsync(
        Guid customerAccountId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.TenantPlan)
            .Where(s => s.CustomerAccountId == customerAccountId && s.TenantId == tenantId && !s.IsDeleted)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetExpiredAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(s =>
                !s.IsDeleted
                && s.ExpiresAt.HasValue
                && s.ExpiresAt.Value < asOfUtc
                && (
                    s.Status == CustomerAccountSubscriptionStatus.Active
                    || s.Status == CustomerAccountSubscriptionStatus.Trial
                )
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetExpiredTrialsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(s =>
                !s.IsDeleted
                && s.Status == CustomerAccountSubscriptionStatus.Trial
                && s.TrialEndsAt.HasValue
                && s.TrialEndsAt.Value < asOfUtc
            )
            .ToListAsync(ct);
    }

    public async Task<int> CountActiveByPlanAsync(Guid planId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .CountAsync(
                s =>
                    s.TenantPlanId == planId
                    && !s.IsDeleted
                    && (
                        s.Status == CustomerAccountSubscriptionStatus.Active
                        || s.Status == CustomerAccountSubscriptionStatus.Trial
                        || s.Status == CustomerAccountSubscriptionStatus.Free
                    ),
                ct
            );
    }

    public async Task<IReadOnlyDictionary<Guid, int>?> CountActiveByPlanIdsAsync(
        IReadOnlyCollection<Guid> planIds,
        CancellationToken ct = default
    )
    {
        if (planIds.Count == 0)
            return new Dictionary<Guid, int>();

        var distinctIds = planIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, int>();

        var result = new Dictionary<Guid, int>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var grouped = await AsNoTracking()
                .Where(s =>
                    batch.Contains(s.TenantPlanId)
                    && !s.IsDeleted
                    && (
                        s.Status == CustomerAccountSubscriptionStatus.Active
                        || s.Status == CustomerAccountSubscriptionStatus.Trial
                        || s.Status == CustomerAccountSubscriptionStatus.Free
                    )
                )
                .GroupBy(s => s.TenantPlanId)
                .Select(g => new { PlanId = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            foreach (var row in grouped)
                result[row.PlanId] = row.Count;
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<Entity?> GetPendingForCustomerAccountAsync(
        Guid customerAccountId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.TenantPlan)
            .FirstOrDefaultAsync(
                s =>
                    s.CustomerAccountId == customerAccountId
                    && s.TenantId == tenantId
                    && !s.IsDeleted
                    && s.Status == CustomerAccountSubscriptionStatus.PendingPayment,
                ct
            );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetPaymobCustomerAccountSubscriptionsDueForRenewalAsync(
        DateTime renewalWindowEnd,
        CancellationToken ct = default
    )
    {
        // Tracked — job updates ExpiresAt and Status on charge result
        return await DbSet
            .Include(s => s.TenantPlan)
            .Where(s =>
                !s.IsDeleted
                && s.Status == CustomerAccountSubscriptionStatus.Active
                && s.IsAutoRenew
                && s.PaymentMethod == "paymob"
                && s.ExternalRef != null
                && // Has saved card token
                s.ExpiresAt.HasValue
                && s.ExpiresAt.Value <= renewalWindowEnd
            )
            .ToListAsync(ct);
    }
}
