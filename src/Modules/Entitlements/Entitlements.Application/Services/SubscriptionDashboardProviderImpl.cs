
using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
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

    public SubscriptionDashboardProviderImpl(ISubscriptionRepository subscriptionRepo)
    {
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<SubscriptionKpiDto> GetKpisAsync(CancellationToken ct = default)
    {
        var allActive = await _subscriptionRepo.GetAllActiveAsync(ct);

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
