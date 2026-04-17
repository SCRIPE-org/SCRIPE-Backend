namespace Entitlements.Application.DTOs;

// ──────────────────────────────────────────────────────────────────
// TENANT PLAN DTOs
// ──────────────────────────────────────────────────────────────────

/// <summary>Full detail response including all feature definitions.</summary>
public sealed record TenantPlanResponse(
    string Id,
    string TenantId,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsActive,
    bool IsPublic,
    int TrialDays,
    int MaxUsers,
    int SortOrder,
    int ActiveSubscriberCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<TenantPlanFeatureResponse> Features
);

/// <summary>Lightweight list item — no feature details loaded.</summary>
public sealed record TenantPlanListResponse(
    string Id,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsActive,
    bool IsPublic,
    int TrialDays,
    int MaxUsers,
    int SortOrder,
    int ActiveSubscriberCount,
    DateTime CreatedAt
);

/// <summary>A single feature definition within a plan.</summary>
public sealed record TenantPlanFeatureResponse(
    string Id,
    string Key,
    string Value,
    string ValueType,
    string? DisplayName
);

/// <summary>Request body for creating a new tenant plan.</summary>
public sealed record CreateTenantPlanRequest(
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsPublic = true,
    int TrialDays = 0,
    int MaxUsers = -1,
    int SortOrder = 0,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features = null
);

/// <summary>Request body for updating an existing tenant plan.</summary>
public sealed record UpdateTenantPlanRequest(
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsActive,
    bool IsPublic,
    int TrialDays,
    int MaxUsers,
    int SortOrder,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features = null
);

/// <summary>Feature definition within a create/update plan request (full replace on update).</summary>
public sealed record UpsertTenantPlanFeatureRequest(
    string Key,
    string Value,
    string ValueType,
    string? DisplayName = null
);

// ──────────────────────────────────────────────────────────────────
// USER SUBSCRIPTION DTOs
// ──────────────────────────────────────────────────────────────────

/// <summary>Full detail response for a user subscription.</summary>
public sealed record UserSubscriptionResponse(
    string Id,
    string UserId,
    string TenantId,
    string TenantPlanId,
    string PlanName,
    string Currency,
    decimal Price,
    string BillingCycle,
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
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

/// <summary>Lightweight list item for the subscriber table.</summary>
public sealed record UserSubscriptionListResponse(
    string Id,
    string UserId,
    string TenantPlanId,
    string PlanName,
    string Status,
    DateTime StartedAt,
    DateTime? ExpiresAt,
    DateTime? TrialEndsAt,
    bool IsExpiringSoon,
    int? DaysRemaining,
    DateTime CreatedAt
);

/// <summary>Request body for assigning a user to a plan.</summary>
public sealed record CreateUserSubscriptionRequest(
    string UserId,
    string TenantPlanId,
    bool IsAutoRenew = true,
    string? Notes = null
);
