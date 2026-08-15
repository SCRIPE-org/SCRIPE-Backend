namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Lifecycle status of a <see cref="PriceQuote"/>. A quote is "a priced calculation with an
/// expiry, nothing more" (Decision Register D-22) — it does not itself reserve capacity or a quota
/// slot. Explicit integer values per architecture rule BE-026.
/// </summary>
public enum PriceQuoteStatus
{
    /// <summary>Calculated and not yet expired or converted.</summary>
    Active = 0,

    /// <summary>Passed <see cref="PriceQuote.ExpiresAtUtc"/> without being converted.</summary>
    Expired = 1,

    /// <summary>Bound to a confirmed reservation (future <c>ConfirmReservationCommand</c> /
    /// D-23 orchestration work package — this work package never sets this value).</summary>
    Converted = 2,
}
