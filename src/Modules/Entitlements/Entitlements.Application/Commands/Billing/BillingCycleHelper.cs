using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Maps SubscriptionType to BillingCycle for invoice generation.
/// SubscriptionType drives billing cycle — Lifetime and Base map to once-off/free.
/// </summary>
public static class BillingCycleHelper
{
    public static BillingCycle ToBillingCycle(SubscriptionType type) => type switch
    {
        SubscriptionType.Monthly  => BillingCycle.Monthly,
        SubscriptionType.Yearly   => BillingCycle.Yearly,
        SubscriptionType.Lifetime => BillingCycle.Lifetime,
        SubscriptionType.Trial    => BillingCycle.Monthly,
        _                         => BillingCycle.Monthly,
    };
}
