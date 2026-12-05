using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;

// SUBSCRIPTION DASHBOARD
/// <summary>
/// Executes read operations to resolve the <see cref="GetSubscriptionDashboard"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSubscriptionDashboardQueryHandler
    : IRequestHandler<GetSubscriptionDashboardQuery, Result<SubscriptionDashboardResponse>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScope;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public GetSubscriptionDashboardQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        ICurrentUser currentUser,
        IDataScopeService dataScope,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _currentUser = currentUser;
        _dataScope = dataScope;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<SubscriptionDashboardResponse>> Handle(
        GetSubscriptionDashboardQuery request,
        CancellationToken ct
    )
    {
        Guid? resolvedTenantId = _currentUser.ContextTenantId
            ?? _currentUser.EffectiveTenantId
            ?? _currentUser.TenantId;

        if (
            !resolvedTenantId.HasValue
            && !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("dashboard.view_system")
        )
        {
            return Result.Failure<SubscriptionDashboardResponse>(
                Error.Forbidden(
                    "Dashboard.GlobalAccessDenied",
                    "Global subscription dashboard access requires platform administrator privileges."
                )
            );
        }

        IReadOnlyList<TenantSubscription> allActive;
        if (resolvedTenantId.HasValue)
        {
            if (_currentUser.ContextTenantId.HasValue)
            {
                allActive = await _subscriptionRepo.GetActiveByTenantIdsAsync(
                    [_currentUser.ContextTenantId.Value],
                    ct
                );
            }
            else
            {
                var accessibleTenantIds = await _dataScope.GetAccessibleTenantIdsAsync(
                    "dashboard.view",
                    ct
                );
                IReadOnlyCollection<Guid> scopedIds = accessibleTenantIds is { Count: > 0 }
                    ? accessibleTenantIds
                    : [resolvedTenantId.Value];
                allActive = await _subscriptionRepo.GetActiveByTenantIdsAsync(scopedIds, ct);
            }
        }
        else
        {
            allActive = await _subscriptionRepo.GetAllActiveAsync(ct);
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

        var allHistory = new List<TenantSubscription>(); // TODO: Add GetAllAsync for full history when needed

        var paidActive = allActive.Where(s => s.Status == SubscriptionStatus.Active).ToList();
        var trialing = allActive.Where(s => s.Status == SubscriptionStatus.Trialing).ToList();

        // ── MRR / ARR ──
        decimal mrr = 0m;
        foreach (var sub in paidActive)
        {
            mrr += sub.Type switch
            {
                SubscriptionType.Monthly => sub.TotalAmountUsd,
                SubscriptionType.Yearly => Math.Round(sub.TotalAmountUsd / 12m, 2),
                _ => 0m,
            };
        }

        // ── Expiring soon (30 days) ──
        var thirtyDaysFromNow = DateTime.UtcNow.AddDays(30);
        var expiringSoon = allActive.Count(s =>
            s.EndDate.HasValue
            && s.EndDate.Value <= thirtyDaysFromNow
            && s.EndDate.Value > DateTime.UtcNow
        );

        // ── Revenue by Edition ──
        var revenueByEdition = paidActive
            .GroupBy(s => s.Edition?.Name ?? "Unknown")
            .Select(g => new RevenueByEditionDto(
                EditionName: g.Key,
                AmountUsd: g.Sum(s => s.TotalAmountUsd),
                SubscriptionCount: g.Count()
            ))
            .OrderByDescending(r => r.AmountUsd)
            .ToList();

        // ── Revenue by Currency ──
        var revenueByCurrency = paidActive
            .GroupBy(s => s.Currency)
            .Select(g => new RevenueByCurrencyDto(
                CurrencyCode: g.Key.ToString(),
                TotalInCurrency: g.Sum(s => s.TotalAmount),
                TotalInUsd: g.Sum(s => s.TotalAmountUsd),
                Count: g.Count()
            ))
            .OrderByDescending(r => r.TotalInUsd)
            .ToList();

        // ── Status Distribution ──
        var statusDistribution = allActive
            .GroupBy(s => s.Status)
            .Select(g => new SubscriptionStatusCountDto(Status: g.Key.ToString(), Count: g.Count()))
            .OrderByDescending(s => s.Count)
            .ToList();

        // ── Growth Trend (placeholder — requires historical data query) ──
        var growthTrend = new List<SubscriptionGrowthDto>();

        // ── Trial Conversion Rate ──
        // Simplified: ratio of active subs that were once trials
        decimal trialConversionRate = 0m;

        // ── Churn Rate 30d ──
        decimal churnRate30d = 0m;

        return new SubscriptionDashboardResponse(
            TotalMrrUsd: mrr,
            TotalArrUsd: mrr * 12m,
            TotalActiveSubscriptions: paidActive.Count,
            TrialSubscriptions: trialing.Count,
            ExpiringSoon30d: expiringSoon,
            RevenueByEdition: revenueByEdition,
            RevenueByCurrency: revenueByCurrency,
            GrowthTrend: growthTrend,
            StatusDistribution: statusDistribution,
            TrialConversionRate: trialConversionRate,
            ChurnRate30d: churnRate30d
        );
    }
}
