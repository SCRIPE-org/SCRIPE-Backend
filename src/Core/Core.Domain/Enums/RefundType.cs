namespace Core.Domain.Enums;

/// <summary>
/// Type of refund applied when canceling or suspending a subscription.
/// </summary>
public enum RefundType
{
    /// <summary>No refund issued.</summary>
    None = 0,

    /// <summary>Full refund of the total subscription amount.</summary>
    Full = 1,

    /// <summary>Pro-rata refund based on remaining days in the billing period.</summary>
    ProRata = 2,
}
