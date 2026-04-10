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

    public async Task<TenantSubscription?> GetActiveBaseAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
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
                    )
                    // B4: include Trialing so handlers can find trial subscriptions
                    && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                    && !s.IsDeleted,
                ct
            );
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetActiveForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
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

    public async Task<IReadOnlyList<TenantSubscription>> GetAllForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.Edition)
            .ThenInclude(e => e.FallbackEdition)
            .Include(s => s.DowngradedFromEdition)
            .Where(s => s.TenantId == tenantId && !s.IsDeleted)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetExpiredSubscriptionsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        // Tracked — reconciliation job needs to modify these
        return await DbSet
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

    public async Task<IReadOnlyList<TenantSubscription>> GetExpiredGracePeriodsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        // Tracked — reconciliation job needs to modify these
        return await DbSet
            .Include(s => s.Edition)
            .ThenInclude(e => e.FallbackEdition)
            .Where(s =>
                // E3: include Suspended so reconciliation handles suspended subs whose grace expired
                (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing || s.Status == SubscriptionStatus.Suspended)
                && s.GracePeriodEndsAt.HasValue
                && s.GracePeriodEndsAt.Value <= asOfUtc
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetTrialSubscriptionsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.Edition)
            .Where(s => s.Status == SubscriptionStatus.Trialing && !s.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetExpiredTrialSubscriptionsAsync(
        DateTime expiredAfter,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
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

    public async Task<IReadOnlyList<TenantSubscription>> GetActiveSubscriptionsByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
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

    public async Task<IReadOnlyList<TenantSubscription>> GetActiveBaseForTenantsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        var ids = tenantIds.ToList();
        return await AsNoTracking()
            .Include(s => s.Edition)
            .Where(s =>
                ids.Contains(s.TenantId)
                && (
                    s.Type == SubscriptionType.Lifetime
                    || s.Type == SubscriptionType.Monthly
                    || s.Type == SubscriptionType.Yearly
                )
                && (
                    s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing
                )
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetAllActiveAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.Edition)
            .Where(s =>
                (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                && !s.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSubscription>> GetAllSubscriptionsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(s => s.Edition)
            .Where(s => !s.IsDeleted)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<TenantSubscription?> GetByStripeSubscriptionIdAsync(
        string stripeSubscriptionId,
        CancellationToken ct = default
    )
    {
        // No AsNoTracking — webhook handlers modify the returned subscription
        return await DbSet
            .Where(s => !s.IsDeleted)
            .Include(s => s.Edition)
            .FirstOrDefaultAsync(
                s => s.StripeSubscriptionId == stripeSubscriptionId,
                ct
            );
    }
}

