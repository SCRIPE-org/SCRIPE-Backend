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
/// Defines utility methods and parameters for the Tenant Stripe Account Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantStripeAccountRepository
    : Repository<TenantStripeAccount, Guid>,
        ITenantStripeAccountRepository
{
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantStripeAccountRepository"/>.
    /// </summary>
    /// <param name="context">Entitlements database context.</param>
    /// <param name="tenantInfoResolver">Optional cross-module resolver used to exclude internal tenants from Stripe Connect account listings.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope used to lift ambient EF query filters strictly under authorized cross-tenant scopes.</param>
    public TenantStripeAccountRepository(
        EntitlementsDbContext context,
        ITenantInfoResolver? tenantInfoResolver = null,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _tenantInfoResolver = tenantInfoResolver;
        _rlsElevation = rlsElevation;
    }

    private bool IsElevatedForCrossTenant =>
        _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob;

    private IQueryable<TenantStripeAccount> QueryNoTracking() =>
        IsElevatedForCrossTenant ? AsNoTrackingIgnoreFilters() : AsNoTracking();

    public override async Task<TenantStripeAccount?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        var query = IsElevatedForCrossTenant ? DbSet.IgnoreQueryFilters() : DbSet;
        return await query.Where(a => !a.IsDeleted).FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    private async Task<List<Guid>> GetInternalIdsListAsync(CancellationToken ct)
    {
        if (_tenantInfoResolver == null)
            return [];

        var ids = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        return ids.Count == 0 ? [] : ids.ToList();
    }

    public async Task<TenantStripeAccount?> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await QueryNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct);
    }

    public async Task<TenantStripeAccount?> GetByStripeAccountIdAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        return await QueryNoTracking()
            .FirstOrDefaultAsync(a => a.StripeAccountId == stripeAccountId && !a.IsDeleted, ct);
    }

    public async Task<bool> ExistsByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        // No !IsDeleted filter: the DB unique index on TenantId (TenantStripeAccountConfiguration)
        // has no filter either, so it applies to soft-deleted rows too — matching here avoids
        // a DbUpdateException on insert when a tenant collides with its own soft-deleted account.
        return await QueryNoTracking().AnyAsync(a => a.TenantId == tenantId, ct);
    }

    public async Task<(IReadOnlyList<TenantStripeAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        ConnectOnboardingStatus? status = null,
        CancellationToken ct = default
    )
    {
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = QueryNoTracking().Where(a => !a.IsDeleted);
        if (internalIds.Count > 0)
            query = query.Where(a => !internalIds.Contains(a.TenantId));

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
        var internalIds = await GetInternalIdsListAsync(ct);
        var query = QueryNoTracking().Where(a => !a.IsDeleted);
        if (internalIds.Count > 0)
            query = query.Where(a => !internalIds.Contains(a.TenantId));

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
