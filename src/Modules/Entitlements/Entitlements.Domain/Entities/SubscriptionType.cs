namespace Entitlements.Domain.Entities;

/// <summary>Type of subscription.</summary>
/// <summary>
/// Represents the SubscriptionType type.
/// </summary>
public enum SubscriptionType
{
    /// <summary>Lifetime (one-time purchase).</summary>
    Lifetime = 0,

    /// <summary>Monthly subscription.</summary>
    Monthly = 1,

    /// <summary>Yearly subscription.</summary>
    Yearly = 2,

    /// <summary>Temporary trial.</summary>
    Trial = 3,

    /// <summary>Purchased module add-on.</summary>
    AddOn = 4,

    /// <summary>Permanently free subscription.</summary>
    Free = 5,
}
