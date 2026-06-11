namespace Entitlements.Domain.Entities;

/// <summary>
/// Billing cycle for pricing lookups.
/// Separate from SubscriptionType to avoid conflating billing with subscription categories.
/// </summary>
public enum BillingCycle
{
    /// <summary>Monthly billing cycle.</summary>
    Monthly = 1,

    /// <summary>Yearly billing cycle (typically discounted vs monthly × 12).</summary>
    Yearly = 2,

    /// <summary>One-time lifetime purchase.</summary>
    Lifetime = 3,
}

/// <summary>
/// Helper to derive BillingCycle from SubscriptionType for pricing lookups.
/// </summary>
public static class BillingCycleHelper
{
    /// <summary>
    /// Maps SubscriptionType → BillingCycle for pricing resolution.
    /// Trial and AddOn use Lifetime pricing slot (but amount is typically $0 for trials).
    /// </summary>
    public static BillingCycle ToBillingCycle(SubscriptionType type) =>
        type switch
        {
            SubscriptionType.Monthly => BillingCycle.Monthly,
            SubscriptionType.Yearly => BillingCycle.Yearly,
            SubscriptionType.Lifetime => BillingCycle.Lifetime,
            SubscriptionType.Trial => BillingCycle.Lifetime, // Trials use the lifetime slot (always $0)
            SubscriptionType.AddOn => BillingCycle.Lifetime, // Add-ons use lifetime slot
            SubscriptionType.Free => BillingCycle.Lifetime,  // Free plans use lifetime slot
            _ => BillingCycle.Lifetime,
        };
}
