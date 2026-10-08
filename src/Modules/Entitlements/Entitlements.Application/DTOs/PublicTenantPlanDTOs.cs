

namespace Entitlements.Application.DTOs;

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// PUBLIC (CLIENT-FACING) TENANT PLAN DTOs
//
// Isolated from admin DTOs by design:
//   - No encrypted IDs (uses plan Name as identifier for client apps)
//   - No audit fields (CreatedAt, UpdatedAt)
//   - No internal counts (ActiveSubscriberCount)
//   - Only published, public plans are returned
//
// This separation allows future enhancements like:
//   - Per-client-app plan filtering
//   - Geo-targeted pricing
//   - A/B test plan variations
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Public plan card shown on a tenant's pricing page.
/// Contains only the information an end-user needs to choose a plan.
/// </summary>
public sealed record PublicTenantPlanResponse(
    string Id,
    string Name,
    string? DisplayName,
    string? Description,
    string? Tagline,
    string? BadgeText,
    string? Color,
    string? IconName,
    int TierLevel,
    int SortOrder,
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    int TrialDays,
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    IReadOnlyList<PublicPlanFeatureResponse> Features,
    IReadOnlyList<PublicPlanPriceResponse> Prices
);

/// <summary>Feature value shown on the plan card (e.g., "10 GB storage").</summary>
/// <summary>
/// Represents the PublicPlanFeatureResponse type.
/// </summary>
public sealed record PublicPlanFeatureResponse(
    string Key,
    string Value,
    string ValueType,
    string? DisplayName
);

/// <summary>Price point shown on the plan card (e.g., "$29/month").</summary>
/// <summary>
/// Represents the PublicPlanPriceResponse type.
/// </summary>
public sealed record PublicPlanPriceResponse(
    string Currency,
    string BillingCycle,
    decimal Amount
);

/// <summary>
/// Lightweight tenant info returned alongside public plans.
/// Allows the client app to show the tenant name and branding.
/// </summary>
public sealed record PublicTenantInfoResponse(
    string Name,
    string Code
);

/// <summary>Wrapper response for the public plans endpoint.</summary>
/// <summary>
/// Represents the PublicTenantPlansPageResponse type.
/// </summary>
public sealed record PublicTenantPlansPageResponse(
    PublicTenantInfoResponse Tenant,
    IReadOnlyList<PublicTenantPlanResponse> Plans
);
