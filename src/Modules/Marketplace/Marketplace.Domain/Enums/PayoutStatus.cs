namespace Marketplace.Domain.Enums;

/// <summary>
/// Defines the lifecycle stages of a developer payout transfer.
/// </summary>
public enum PayoutStatus
{
    /// <summary>Payout has been calculated but not yet initiated.</summary>
    Pending = 0,

    /// <summary>Stripe transfer is in progress.</summary>
    Processing = 1,

    /// <summary>Funds successfully transferred to the developer's account.</summary>
    Paid = 2,

    /// <summary>Transfer failed — requires manual intervention or retry.</summary>
    Failed = 3
}
