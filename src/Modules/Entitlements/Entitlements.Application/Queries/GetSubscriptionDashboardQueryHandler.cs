using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SUBSCRIPTION DASHBOARD
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetSubscriptionDashboardQueryHandler
    : IQueryHandler<GetSubscriptionDashboardQuery, SubscriptionDashboardResponse>
{
    private readonly ISubscriptionRepository _subscriptionRepo;

    public GetSubscriptionDashboardQueryHandler(ISubscriptionRepository subscriptionRepo)
    {
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result<SubscriptionDashboardResponse>> Handle(
        GetSubscriptionDashboardQuery request,
        CancellationToken ct
    )
    {
        // Get all subscriptions (including historical for trend analysis)
        var allActive = await _subscriptionRepo.GetAllActiveAsync(ct);
        var allHistory = new List<TenantSubscription>(); // TODO: Add GetAllAsync for full history when needed

        var paidActive = allActive.Where(s => s.Status == SubscriptionStatus.Active).ToList();
        var trialing = allActive.Where(s => s.Status == SubscriptionStatus.Trialing).ToList();

        // â”€â”€ MRR / ARR â”€â”€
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

        // â”€â”€ Expiring soon (30 days) â”€â”€
        var thirtyDaysFromNow = DateTime.UtcNow.AddDays(30);
        var expiringSoon = allActive.Count(s =>
            s.EndDate.HasValue
            && s.EndDate.Value <= thirtyDaysFromNow
            && s.EndDate.Value > DateTime.UtcNow
        );

        // â”€â”€ Revenue by Edition â”€â”€
        var revenueByEdition = paidActive
            .GroupBy(s => s.Edition?.Name ?? "Unknown")
            .Select(g => new RevenueByEditionDto(
                EditionName: g.Key,
                AmountUsd: g.Sum(s => s.TotalAmountUsd),
                SubscriptionCount: g.Count()
            ))
            .OrderByDescending(r => r.AmountUsd)
            .ToList();

        // â”€â”€ Revenue by Currency â”€â”€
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

        // â”€â”€ Status Distribution â”€â”€
        var statusDistribution = allActive
            .GroupBy(s => s.Status)
            .Select(g => new SubscriptionStatusCountDto(Status: g.Key.ToString(), Count: g.Count()))
            .OrderByDescending(s => s.Count)
            .ToList();

        // â”€â”€ Growth Trend (placeholder â€” requires historical data query) â”€â”€
        var growthTrend = new List<SubscriptionGrowthDto>();

        // â”€â”€ Trial Conversion Rate â”€â”€
        // Simplified: ratio of active subs that were once trials
        decimal trialConversionRate = 0m;

        // â”€â”€ Churn Rate 30d â”€â”€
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
