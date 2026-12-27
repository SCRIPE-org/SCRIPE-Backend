using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Implements the Core <see cref="ISubscriptionDashboardProvider"/> interface.
/// Provides subscription KPIs for the main dashboard overview.
/// Registered via DI to override the NoOp default.
/// </summary>
public class SubscriptionDashboardProviderImpl : ISubscriptionDashboardProvider
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IRlsElevationScope? _rlsElevation;

    public SubscriptionDashboardProviderImpl(
        ISubscriptionRepository subscriptionRepo,
        ICurrentUser currentUser,
        ITenantInfoResolver? tenantInfoResolver = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _currentUser = currentUser;
        _tenantInfoResolver = tenantInfoResolver;
        _rlsElevation = rlsElevation;
    }

    public async Task<SubscriptionKpiDto> GetKpisAsync(
        IReadOnlyCollection<Guid>? tenantIds = null,
        CancellationToken ct = default
    )
    {
        IReadOnlyList<TenantSubscription> allActive;
        if (tenantIds is not null)
        {
            if (tenantIds.Count == 0)
            {
                return new SubscriptionKpiDto(0m, 0, 0);
            }

            // Hierarchy / scoped tenant list from authorized DataScopeService:
            // use read-only RlsHierarchyScope so PostgreSQL app.allowed_tenant_ids covers all listed tenants.
            using var hierarchyScope = RlsHierarchyScope.Begin(tenantIds);
            allActive = await _subscriptionRepo.GetActiveByTenantIdsAsync(tenantIds, ct);
        }
        else
        {
            Guid? resolvedTenantId = _currentUser.ContextTenantId
                ?? _currentUser.EffectiveTenantId
                ?? _currentUser.TenantId;

            if (resolvedTenantId.HasValue)
            {
                allActive = await _subscriptionRepo.GetActiveByTenantIdsAsync(
                    [resolvedTenantId.Value],
                    ct
                );
            }
            else if (
                _currentUser.IsAuthenticated
                && _currentUser.IsOperationalUser
                && _currentUser.ClaimTenantId is null
                && !_currentUser.IsMembershipContext
                && (
                    _currentUser.IsSystemProtectedUser
                    || _currentUser.HasPermission("dashboard.view_system")
                )
            )
            {
                using var rlsScope = _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "SubscriptionDashboardProviderImpl.GetKpisAsync"
                );
                allActive = await _subscriptionRepo.GetAllActiveAsync(ct);
            }
            else
            {
                return new SubscriptionKpiDto(0m, 0, 0);
            }
        }

        var internalIds =
            _tenantInfoResolver != null
                ? await _tenantInfoResolver.GetInternalTenantIdsAsync(ct)
                : new HashSet<Guid>();
        allActive = allActive
            .Where(s =>
                s.Edition?.Scope != EditionScope.Internal && !internalIds.Contains(s.TenantId)
            )
            .ToList();

        var paidActive = allActive.Where(s => s.Status == SubscriptionStatus.Active).ToList();

        var trialing = allActive.Where(s => s.Status == SubscriptionStatus.Trialing).ToList();

        // MRR = Sum of all active paid subscriptions normalized to monthly USD
        // Monthly subs: TotalAmountUsd as-is
        // Yearly subs: TotalAmountUsd / 12
        // Lifetime subs: excluded from MRR
        decimal mrr = 0m;
        foreach (var sub in paidActive)
        {
            mrr += sub.Type switch
            {
                SubscriptionType.Monthly => sub.TotalAmountUsd,
                SubscriptionType.Yearly => Math.Round(sub.TotalAmountUsd / 12m, 2),
                _ => 0m, // Lifetime, Trial, AddOn don't contribute to MRR
            };
        }

        return new SubscriptionKpiDto(
            TotalMrrUsd: mrr,
            TotalActiveSubscriptions: paidActive.Count,
            TrialSubscriptions: trialing.Count
        );
    }
}
