namespace Entitlements.Domain.Entities;

/// <summary>Lifecycle status of a subscription.</summary>
/// <summary>
/// Represents the SubscriptionStatus type.
/// </summary>
public enum SubscriptionStatus
{
    /// <summary>Fully active and paid.</summary>
    Active = 0,

    /// <summary>In trial period (Phase 2).</summary>
    Trialing = 1,

    /// <summary>Payment failed, in grace period (Phase 2).</summary>
    PastDue = 2,

    /// <summary>Suspended by admin or system (Phase 2).</summary>
    Suspended = 3,

    /// <summary>Canceled by user (Phase 2).</summary>
    Canceled = 4,

    /// <summary>Trial ended without conversion (Phase 2).</summary>
    Expired = 5,

    /// <summary>Checkout created but payment not yet received.</summary>
    PendingPayment = 6,
}
