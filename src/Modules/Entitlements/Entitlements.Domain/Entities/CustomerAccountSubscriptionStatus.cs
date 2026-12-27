namespace Entitlements.Domain.Entities;

/// <summary>
/// Lifecycle status for a customer account's subscription to a tenant plan (Tier 2).
/// </summary>
public enum CustomerAccountSubscriptionStatus
{
    /// <summary>On the free plan — no payment required.</summary>
    Free = 0,

    /// <summary>In trial period — full access, payment not yet taken.</summary>
    Trial = 1,

    /// <summary>Paid and currently active.</summary>
    Active = 2,

    /// <summary>Payment failed, in grace period — limited access.</summary>
    PastDue = 3,

    /// <summary>Explicitly cancelled by an operational user or customer account.</summary>
    Cancelled = 4,

    /// <summary>Subscription period ended and was not renewed.</summary>
    Expired = 5,

    /// <summary>Awaiting payment via Stripe Checkout (self-service flow).</summary>
    PendingPayment = 6,
}
