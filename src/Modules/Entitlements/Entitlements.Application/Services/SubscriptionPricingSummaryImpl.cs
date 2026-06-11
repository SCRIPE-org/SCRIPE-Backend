
using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Core.Application.Common;

namespace Entitlements.Application.Services;

/// <summary>
/// Implements the Core <see cref="ISubscriptionPricingSummary"/> interface.
/// This is the bridge that lets Identity read subscription pricing
/// without importing the Entitlements module.
/// Registered as the real implementation via DI (overrides the NoOp default).
/// </summary>
public class SubscriptionPricingSummaryImpl : ISubscriptionPricingSummary
{
    private readonly ISubscriptionRepository _subscriptionRepo;

    public SubscriptionPricingSummaryImpl(ISubscriptionRepository subscriptionRepo)
    {
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<TenantPricingSummaryDto?> GetForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return null;

        return MapToDto(subscription);
    }

    public async Task<Dictionary<Guid, TenantPricingSummaryDto>> GetForTenantsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        var result = new Dictionary<Guid, TenantPricingSummaryDto>();

        var subscriptions = await _subscriptionRepo.GetActiveBaseForTenantsAsync(tenantIds, ct);

        foreach (var sub in subscriptions)
        {
            result[sub.TenantId] = MapToDto(sub);
        }

        return result;
    }

    private static TenantPricingSummaryDto MapToDto(TenantSubscription sub)
    {
        return new TenantPricingSummaryDto(
            SubscriptionCurrency: sub.Currency.ToString(),
            TotalAmount: sub.TotalAmount,
            TotalAmountUsd: sub.TotalAmountUsd,
            BillingCycle: BillingCycleHelper.ToBillingCycle(sub.Type).ToString(),
            SubscriptionStatus: sub.Status.ToString(),
            SubscriptionEndDate: sub.EndDate,
            HasOverrideAdjustments: sub.AdjustmentAmount != 0
        );
    }
}
