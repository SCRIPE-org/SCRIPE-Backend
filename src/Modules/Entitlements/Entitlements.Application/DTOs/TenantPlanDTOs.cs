namespace Entitlements.Application.DTOs;

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// TENANT PLAN DTOs (Elevated — Tier 1 parity)
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>Full detail response including features, prices, versions, and lifecycle data.</summary>
/// <summary>
/// Represents the TenantPlanResponse type.
/// </summary>
public sealed record TenantPlanResponse(
    string Id,
    string TenantId,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string Status,
    bool IsActive,
    bool IsPublic,
    bool IsRetired,
    int SortOrder,
    string? BadgeText,
    string? Color,
    string? IconName,
    int? MaxSubscribers,
    int MaxUsers,
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    int TrialDays,
    int GracePeriodDays,
    string? FallbackPlanId,
    int TierLevel,
    int CurrentVersion,
    int ActiveSubscriberCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<TenantPlanFeatureResponse> Features,
    IReadOnlyList<TenantPlanPriceResponse> Prices,
    IReadOnlyList<TenantPlanVersionResponse> Versions
);

/// <summary>Lightweight list item — no feature or price details loaded.</summary>
/// <summary>
/// Represents the TenantPlanListResponse type.
/// </summary>
public sealed record TenantPlanListResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string Status,
    bool IsActive,
    bool IsPublic,
    bool IsRetired,
    string? BadgeText,
    string? Color,
    int? MaxSubscribers,
    int SortOrder,
    int TierLevel,
    int CurrentVersion,
    int ActiveSubscriberCount,
    DateTime CreatedAt
);

/// <summary>A feature assignment within a plan (references feature definition catalog).</summary>
/// <summary>
/// Represents the TenantPlanFeatureResponse type.
/// </summary>
public sealed record TenantPlanFeatureResponse(
    string Id,
    string FeatureDefinitionId,
    string Key,
    string Value,
    string ValueType,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Category
);

/// <summary>A price point within a plan (multi-currency Ã— multi-cycle).</summary>
/// <summary>
/// Represents the TenantPlanPriceResponse type.
/// </summary>
public sealed record TenantPlanPriceResponse(
    string Id,
    string Currency,
    string BillingCycle,
    decimal Amount
);

/// <summary>An immutable version snapshot created when a plan is published.</summary>
/// <summary>
/// Represents the TenantPlanVersionResponse type.
/// </summary>
public sealed record TenantPlanVersionResponse(
    string Id,
    int VersionNumber,
    string? ChangeNotes,
    string FeatureValuesJson,
    string? PricingSnapshotJson,
    string Status,
    DateTime? PublishedAt,
    string? PublishedBy,
    DateTime CreatedAt
);

/// <summary>Request body for creating a new tenant plan.</summary>
/// <summary>
/// Represents the CreateTenantPlanRequest type.
/// </summary>
public sealed record CreateTenantPlanRequest(
    string Name,
    string? DisplayNameEn = null,
    string? DisplayNameAr = null,
    string? Description = null,
    string? Tagline = null,
    bool IsPublic = true,
    string? BadgeText = null,
    string? Color = null,
    string? IconName = null,
    int? MaxSubscribers = null,
    int MaxUsers = -1,
    bool AllowMonthly = true,
    bool AllowYearly = true,
    bool AllowLifetime = false,
    bool AllowTrial = true,
    bool IsSelfServiceEnabled = true,
    bool IsContactSalesOnly = false,
    int TrialDays = 0,
    int GracePeriodDays = 0,
    string? FallbackPlanId = null,
    int TierLevel = 0,
    int SortOrder = 0,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features = null,
    IReadOnlyList<UpsertTenantPlanPriceRequest>? Prices = null
);

/// <summary>Request body for updating an existing tenant plan.</summary>
/// <summary>
/// Represents the UpdateTenantPlanRequest type.
/// </summary>
public sealed record UpdateTenantPlanRequest(
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    bool IsActive,
    bool IsPublic,
    string? BadgeText,
    string? Color,
    string? IconName,
    int? MaxSubscribers,
    int MaxUsers,
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    int TrialDays,
    int GracePeriodDays,
    string? FallbackPlanId,
    int TierLevel,
    int SortOrder,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features = null,
    IReadOnlyList<UpsertTenantPlanPriceRequest>? Prices = null
)
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>Feature assignment request (references a TenantFeatureDefinition by ID).</summary>
/// <summary>
/// Represents the UpsertTenantPlanFeatureRequest type.
/// </summary>
public sealed record UpsertTenantPlanFeatureRequest(string FeatureDefinitionId, string Value);

/// <summary>Price point request (currency Ã— cycle Ã— amount).</summary>
/// <summary>
/// Represents the UpsertTenantPlanPriceRequest type.
/// </summary>
public sealed record UpsertTenantPlanPriceRequest(
    string Currency,
    string BillingCycle,
    decimal Amount
);

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// CUSTOMER ACCOUNT SUBSCRIPTION DTOs (Enhanced)
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>Full detail response for a customer account subscription.</summary>
/// <summary>
/// Represents the CustomerAccountSubscriptionResponse type.
/// </summary>
public sealed record CustomerAccountSubscriptionResponse(
    string Id,
    string CustomerAccountId,
    string? CustomerAccountName,
    string? CustomerAccountEmail,
    string TenantId,
    string TenantPlanId,
    string PlanName,
    string Status,
    DateTime StartedAt,
    DateTime? ExpiresAt,
    DateTime? CancelledAt,
    DateTime? TrialEndsAt,
    bool IsAutoRenew,
    bool IsActive,
    bool IsExpiringSoon,
    int? DaysRemaining,
    string? ExternalRef,
    string? Notes,
    int? TenantPlanVersionNumber,
    string? PromotionId,
    string? PromotionCode,
    decimal DiscountAmount,
    decimal? OriginalPrice,
    string? PaymentMethod,
    bool IsSelfService,
    DateTime? GracePeriodEndsAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

/// <summary>Lightweight list item for the subscriber table.</summary>
/// <summary>
/// Represents the CustomerAccountSubscriptionListResponse type.
/// </summary>
public sealed record CustomerAccountSubscriptionListResponse(
    string Id,
    string CustomerAccountId,
    string? CustomerAccountName,
    string? CustomerAccountEmail,
    string TenantPlanId,
    string PlanName,
    string Status,
    DateTime StartedAt,
    DateTime? ExpiresAt,
    DateTime? TrialEndsAt,
    bool IsExpiringSoon,
    int? DaysRemaining,
    string? PromotionCode,
    bool IsSelfService,
    DateTime CreatedAt
);

/// <summary>Request body for assigning a customer account to a plan.</summary>
/// <summary>
/// Represents the CreateCustomerAccountSubscriptionRequest type.
/// </summary>
public sealed record CreateCustomerAccountSubscriptionRequest(
    string CustomerAccountId,
    string TenantPlanId,
    string BillingCycle = "Monthly",
    bool IsAutoRenew = true,
    string? Notes = null,
    string? PromotionCode = null
);

/// <summary>Request body for customer account self-service subscription (Stripe Connect checkout flow).</summary>
/// <summary>
/// Represents the SelfSubscribeRequest type.
/// </summary>
public sealed record SelfSubscribeRequest(string PlanName, string BillingCycle = "Monthly");
