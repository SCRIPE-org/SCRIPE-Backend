using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Stripe Account Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantStripeAccountRepository
    : Repository<TenantStripeAccount, Guid>,
        ITenantStripeAccountRepository
{
    public TenantStripeAccountRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<TenantStripeAccount?> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct);
    }

    public async Task<TenantStripeAccount?> GetByStripeAccountIdAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(a => a.StripeAccountId == stripeAccountId && !a.IsDeleted, ct);
    }

    public async Task<bool> ExistsByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        // No !IsDeleted filter: the DB unique index on TenantId (TenantStripeAccountConfiguration)
        // has no filter either, so it applies to soft-deleted rows too — matching here avoids
        // a DbUpdateException on insert when a tenant collides with its own soft-deleted account.
        return await AsNoTracking().AnyAsync(a => a.TenantId == tenantId, ct);
    }

    public async Task<(IReadOnlyList<TenantStripeAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        ConnectOnboardingStatus? status = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(a => !a.IsDeleted);

        if (status.HasValue)
            query = query.Where(a => a.OnboardingStatus == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(a =>
                a.StripeAccountId.Contains(search)
                || (a.Country != null && a.Country.Contains(search))
            );

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(
        int Total,
        int Active,
        int PendingOnboarding,
        int Disabled
    )> GetAccountStatusCountsAsync(CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(a => !a.IsDeleted);

        var total = await query.CountAsync(ct);
        var active = await query.CountAsync(a => a.ChargesEnabled && a.PayoutsEnabled, ct);
        var pendingOnboarding = await query.CountAsync(
            a => !a.ChargesEnabled || !a.PayoutsEnabled,
            ct
        );
        var disabled = await query.CountAsync(a => a.DisabledReason != null, ct);

        return (total, active, pendingOnboarding, disabled);
    }
}
