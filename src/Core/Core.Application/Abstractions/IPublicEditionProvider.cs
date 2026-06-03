namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module abstraction for querying public-facing editions
/// for the self-service signup flow.
///
/// Implemented by Entitlements.Infrastructure.
/// Consumed by the Auth (Identity) signup controller.
///
/// When Entitlements module is NOT loaded, falls back to a NoOp
/// that returns an empty list (signup proceeds without plan selection).
/// </summary>
public interface IPublicEditionProvider
{
    /// <summary>
    /// Returns active, self-service-enabled system editions
    /// with pricing info, ordered by tier level.
    /// All IDs are AES-encrypted for public consumption.
    /// </summary>
    Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(CancellationToken ct = default);
}

/// <summary>
/// Public-facing edition info for the signup plan picker.
/// Excludes all internal/admin-only fields.
/// </summary>
public sealed record PublicEditionDto(
    /// <summary>AES-encrypted edition ID</summary>
    string Id,
    string Name,
    string? Tagline,
    int Tier,
    /// <summary>Price per month in the smallest currency unit (cents). Null = free.</summary>
    decimal? MonthlyPrice,
    /// <summary>Price per year in the smallest currency unit (cents). Null = free.</summary>
    decimal? AnnualPrice,
    /// <summary>ISO 4217 currency code</summary>
    string Currency,
    /// <summary>Trial length in days (0 = no trial)</summary>
    int TrialDays,
    /// <summary>UI badge: "Most Popular", "Best Value", etc.</summary>
    string? Badge,
    /// <summary>Top features to display on the plan card</summary>
    IReadOnlyList<string> TopFeatures,
    /// <summary>
    /// How checkout works: "free" (no payment), "trial" (start trial),
    /// "checkout" (Stripe payment), "contact-sales" (enterprise)
    /// </summary>
    string CheckoutMode,
    /// <summary>Whether this is the recommended/default plan</summary>
    bool IsRecommended
);
