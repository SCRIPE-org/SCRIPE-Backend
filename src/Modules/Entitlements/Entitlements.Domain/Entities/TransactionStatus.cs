namespace Entitlements.Domain.Entities;

/// <summary>Status of a payment transaction attempt.</summary>
/// <summary>
/// Represents the TransactionStatus type.
/// </summary>
public enum TransactionStatus
{
    /// <summary>Transaction initiated, awaiting gateway response.</summary>
    Pending = 0,

    /// <summary>Payment succeeded.</summary>
    Succeeded = 1,

    /// <summary>Payment failed (card declined, insufficient funds, etc.).</summary>
    Failed = 2,

    /// <summary>Payment was refunded.</summary>
    Refunded = 3,

    /// <summary>Payment partially refunded.</summary>
    PartiallyRefunded = 4,
}
