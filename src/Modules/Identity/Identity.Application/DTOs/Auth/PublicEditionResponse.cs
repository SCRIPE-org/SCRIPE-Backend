namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Public-facing edition info for the signup plan picker.
/// Excludes internal/admin-only fields.
/// </summary>
/// <param name="Id">Encrypted edition ID</param>
/// <param name="Name">Display name.</param>
/// <param name="Tagline">Short marketing tagline for the edition.</param>
/// <param name="Tier">Numeric subscription tier level for ordering.</param>
/// <param name="MonthlyPrice">Price per month in the smallest currency unit (cents)</param>
/// <param name="AnnualPrice">Price per year in the smallest currency unit (cents)</param>
/// <param name="Currency">ISO 4217 currency code</param>
/// <param name="TrialDays">Trial length in days (0 = no trial)</param>
/// <param name="Badge">UI badge: "Most Popular", "Best Value", etc.</param>
/// <param name="TopFeatures">Top features to display on the plan card</param>
/// <param name="CheckoutMode">How checkout works: "free" (no payment), "trial" (start trial), "checkout" (Stripe payment), "contact-sales" (enterprise)</param>
/// <param name="IsRecommended">Whether this is the recommended/default plan</param>
public sealed record PublicEditionResponse(
    string Id,
    string Name,
    string? Tagline,
    int Tier,
    decimal? MonthlyPrice,
    decimal? AnnualPrice,
    string Currency,
    int TrialDays,
    string? Badge,
    IReadOnlyList<string> TopFeatures,
    string CheckoutMode,
    bool IsRecommended
);
