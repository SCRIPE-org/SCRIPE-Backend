namespace Identity.Domain.Enums;

/// <summary>
/// Pricing model for login themes in the marketplace.
/// </summary>
public enum ThemePricingType
{
    /// <summary>
    /// Available to ALL tenants regardless of edition.
    /// </summary>
    Free = 0,

    /// <summary>
    /// Included with editions at or above MinTierLevel.
    /// Can ALSO be individually purchasable (if IsAlsoBuyable = true + Price set).
    /// </summary>
    EditionGated = 1,

    /// <summary>
    /// ONLY available via one-time purchase. Never included in any edition.
    /// </summary>
    StandaloneOnly = 2,
}
