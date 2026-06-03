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
    /// with full feature data, ordered by tier level.
    /// All IDs are AES-encrypted for public consumption.
    /// </summary>
    Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(CancellationToken ct = default);
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

/// <summary>
/// Rich feature value for a specific edition — used in plan cards and
/// the full feature comparison table.
/// </summary>
public sealed record PublicFeatureDto(
    /// <summary>Display name in English, e.g. "Max Admins Per Tenant"</summary>
    string Name,
    /// <summary>Display name in Arabic (null if not set)</summary>
    string? NameAr,
    /// <summary>Feature description / tooltip text</summary>
    string? Description,
    /// <summary>
    /// UI grouping, e.g. "Modules", "Quotas", "Security", "Support".
    /// Used to create category sections in the comparison table.
    /// </summary>
    string Category,
    /// <summary>"Boolean" | "Numeric" | "Text"</summary>
    string ValueType,
    /// <summary>
    /// The value for THIS edition:
    ///   Boolean → "true" or "false"
    ///   Numeric → "10", "-1" (unlimited), "100"
    ///   Text    → "24/7 Support", "1 GB", "Community only"
    /// </summary>
    string Value,
    /// <summary>Sort order within its category</summary>
    int SortOrder,
    /// <summary>
    /// Per-edition display label override (English).
    /// When set, plan cards show this text instead of the feature name + raw value.
    /// E.g., "Up to 25 Admins" instead of "Max Admins: 25".
    /// </summary>
    string? DisplayLabelEn = null,
    /// <summary>Per-edition display label override (Arabic).</summary>
    string? DisplayLabelAr = null,
    /// <summary>If true, this is a marketing feature (e.g. "24/7 Support") — not enforced at runtime.</summary>
    bool IsMarketingOnly = false
);

/// <summary>
/// Public-facing edition info for the signup plan picker and comparison table.
/// Excludes all internal/admin-only fields.
/// </summary>
public sealed record PublicEditionDto(
    /// <summary>AES-encrypted edition ID</summary>
    string Id,
    string Name,
    string? Tagline,
    int Tier,
    /// <summary>Edition category for tab grouping (e.g. "General", "ERP"). Null = uncategorized.</summary>
    string? Category,
    /// <summary>Price per month (USD). Null = free.</summary>
    decimal? MonthlyPrice,
    /// <summary>Price per year (USD). Null = free.</summary>
    decimal? AnnualPrice,
    /// <summary>ISO 4217 currency code</summary>
    string Currency,
    /// <summary>Trial length in days (0 = no trial)</summary>
    int TrialDays,
    /// <summary>UI badge: "Most Popular", "Best Value", etc.</summary>
    string? Badge,
    /// <summary>Top 5 highlight features shown on the plan card</summary>
    IReadOnlyList<PublicFeatureDto> TopFeatures,
    /// <summary>ALL visible features — used by the full comparison table</summary>
    IReadOnlyList<PublicFeatureDto> AllFeatures,
    /// <summary>
    /// How checkout works: "free" | "trial" | "checkout" | "contact-sales"
    /// </summary>
    string CheckoutMode,
    /// <summary>Whether this is the recommended/highlighted plan</summary>
    bool IsRecommended
);
