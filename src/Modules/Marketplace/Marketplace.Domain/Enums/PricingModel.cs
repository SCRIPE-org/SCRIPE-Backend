namespace Marketplace.Domain.Enums;

/// <summary>
/// Defines the pricing model for an app listing in the marketplace.
/// Determines how users are charged and what billing infrastructure is used.
/// </summary>
public enum PricingModel
{
    /// <summary>Completely free — no charge to install or use.</summary>
    Free = 0,

    /// <summary>One-time purchase — single payment grants lifetime access.</summary>
    PaidOnce = 1,

    /// <summary>Recurring subscription — monthly or annual billing cycle.</summary>
    Subscription = 2,

    /// <summary>Free core features with optional paid premium upgrades.</summary>
    Freemium = 3,

    /// <summary>Per-seat pricing — cost scales with number of active users.</summary>
    PerSeat = 4,

    /// <summary>Usage-based — charges based on API calls, storage, or compute consumed.</summary>
    UsageBased = 5
}
