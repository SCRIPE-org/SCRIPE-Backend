namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module abstraction for querying public-facing editions and categories
/// for the self-service signup flow.
///
/// Implemented by Entitlements.Infrastructure.
/// Consumed by the Auth (Identity) signup controller.
///
/// When Entitlements module is NOT loaded, falls back to a NoOp
/// that returns empty lists (signup proceeds without plan selection).
/// </summary>
public interface IPublicEditionProvider
{
    /// <summary>
    /// Returns active, self-service-enabled system editions for the given category,
    /// with full feature data ordered by TierLevel.
    ///
    /// All IDs are AES-encrypted for public consumption.
    ///
    /// Pricing is resolved for the requested currency:
    ///   1. Exact match for (currency, billingCycle) from EditionPrices
    ///   2. Falls back to USD if no row for the requested currency
    ///   3. Conversion not performed — callers must handle display-only conversion externally
    ///
    /// Caching: Redis key entitlements:catalog:{categoryKey}:{currency}:{lang}
    ///          Invalidated on edition/price write via IInvalidatesCache.
    /// </summary>
    /// <param name="categoryKey">
    /// Category slug to filter by (e.g. "general", "erp", "healthcare").
    /// Null = return all categories (legacy behaviour).
    /// </param>
    /// <param name="currency">ISO 4217 code, e.g. "USD", "EUR", "SAR". Defaults to "USD".</param>
    /// <param name="lang">Language code for localized display labels, e.g. "en", "ar". Defaults to "en".</param>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(
        string? categoryKey = null,
        string currency = "USD",
        string lang = "en",
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns all active, self-service-enabled edition categories with
    /// "from price" signal for the signup category picker.
    ///
    /// Ordered by EditionCategory.SortOrder.
    ///
    /// Caching: Redis key entitlements:catalog:categories:{currency}
    ///          Invalidated on category/edition write.
    /// </summary>
    /// <param name="currency">ISO 4217 code for "from" price calculation. Defaults to "USD".</param>
    /// <param name="lang">Language code for localized names. Defaults to "en".</param>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<PublicCategoryDto>> GetPublicCategoriesAsync(
        string currency = "USD",
        string lang = "en",
        CancellationToken ct = default
    );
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
    /// <summary>Edition category key for tab grouping (e.g. "general", "erp"). Null = uncategorized.</summary>
    string? CategoryKey,
    /// <summary>Localized edition category display name (language-resolved). Null = uncategorized.</summary>
    string? CategoryDisplayName,
    /// <summary>Price per month in the requested currency. Null = free / custom.</summary>
    decimal? MonthlyPrice,
    /// <summary>Price per year in the requested currency. Null = free / custom.</summary>
    decimal? AnnualPrice,
    /// <summary>ISO 4217 currency code of the returned prices.</summary>
    string Currency,
    /// <summary>
    /// Display intent for price: "amount" = show MonthlyPrice, "free" = $0, "custom" = contact-sales.
    /// Frontend branches purely on this field — never infers from MonthlyPrice.
    /// </summary>
    string PriceDisplay,
    /// <summary>Trial length in days (0 = no trial)</summary>
    int TrialDays,
    /// <summary>UI badge: "Most Popular", "Best Value", etc.</summary>
    string? Badge,
    /// <summary>Top 5 highlight features shown on the plan card</summary>
    IReadOnlyList<PublicFeatureDto> TopFeatures,
    /// <summary>ALL visible features — used by the full comparison table</summary>
    IReadOnlyList<PublicFeatureDto> AllFeatures,
    /// <summary>
    /// How checkout works: "free" | "trial" | "checkout" | "contact-sales".
    /// Server-authoritative: frontend never infers this.
    /// </summary>
    string CheckoutMode,
    /// <summary>Whether this is the recommended/highlighted plan</summary>
    bool IsRecommended
);

/// <summary>
/// Public-facing edition category info for the signup category picker.
/// Shows the "from price" signal for each vertical.
/// </summary>
public sealed record PublicCategoryDto(
    /// <summary>Encrypted category ID</summary>
    string Id,
    /// <summary>Stable slug key (e.g. "general", "erp", "healthcare")</summary>
    string Key,
    /// <summary>Localized display name (language-resolved, e.g. "General", "ERP Suite")</summary>
    string DisplayName,
    /// <summary>Localized short description in English. Null if not set.</summary>
    string? Description,
    /// <summary>Arabic description for bilingual Discovery step cards. Null if not set.</summary>
    string? DescriptionAr,
    /// <summary>
    /// Lucide icon name for this category (e.g. "building-2", "heart-pulse", "factory").
    /// Frontend renders dynamic icons without hardcoding by slug.
    /// </summary>
    string? IconKey,
    /// <summary>
    /// Lowest available monthly price in this category for the requested currency.
    /// Null if all plans are free or contact-sales-only.
    /// </summary>
    decimal? FromPriceMonthly,
    /// <summary>ISO 4217 currency code of FromPriceMonthly.</summary>
    string Currency,
    /// <summary>Sort order for display (ascending).</summary>
    int SortOrder
);
