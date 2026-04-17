namespace Entitlements.Domain.Entities;

/// <summary>
/// Billing cycle for a tenant-defined plan (Tier 2).
/// Determines how often a user is charged for access to the plan.
/// </summary>
public enum PlanBillingCycle
{
    /// <summary>Free plan — no charge, always active.</summary>
    Free = 0,

    /// <summary>Charged every calendar month.</summary>
    Monthly = 1,

    /// <summary>Charged once per year.</summary>
    Yearly = 2,

    /// <summary>One-time charge, never expires.</summary>
    Lifetime = 3,
}
