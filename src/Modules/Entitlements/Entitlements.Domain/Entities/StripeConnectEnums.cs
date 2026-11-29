namespace Entitlements.Domain.Entities;

/// <summary>
/// Tracks the Connect onboarding lifecycle for a tenant's Stripe Express account.
/// </summary>
public enum ConnectOnboardingStatus
{
    /// <summary>Tenant has not started Stripe Connect onboarding.</summary>
    NotStarted = 0,

    /// <summary>Onboarding link generated, awaiting Stripe KYC/identity verification.</summary>
    Pending = 1,

    /// <summary>Partial onboarding — Stripe requires additional documents.</summary>
    Restricted = 2,

    /// <summary>Fully verified — ChargesEnabled and PayoutsEnabled are true.</summary>
    Complete = 3,
}

/// <summary>
/// Type of Stripe Connect account. Express is the recommended default.
/// </summary>
public enum StripeAccountType
{
    /// <summary>Stripe-hosted onboarding and dashboard. Recommended for marketplaces.</summary>
    Express = 0,

    /// <summary>Full Stripe dashboard access. For platforms with advanced users.</summary>
    Standard = 1,
}

/// <summary>
/// Lifecycle status of a platform commission record.
/// </summary>
public enum CommissionStatus
{
    /// <summary>Payment received but commission not yet settled.</summary>
    Pending = 0,

    /// <summary>Commission successfully collected by the platform.</summary>
    Collected = 1,

    /// <summary>Full commission refunded due to charge refund.</summary>
    Refunded = 2,

    /// <summary>Partial commission refunded (proportional to charge refund).</summary>
    PartiallyRefunded = 3,
}
