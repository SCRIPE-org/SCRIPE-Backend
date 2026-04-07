namespace Entitlements.Application.DTOs;

// ═══════════════════════════════════════════════════════════════
// Tenant Plan Requests
// ═══════════════════════════════════════════════════════════════

/// <summary>Request to create a new tenant plan.</summary>
public sealed record CreateTenantPlanRequest(
    string Name,
    string? Description,
    decimal Price,
    string? Currency,
    string? BillingCycle,
    string? PaymentMode,
    int? TrialDays,
    int SortOrder = 0,
    bool IsDefault = false,
    List<CreatePlanFeatureRequest>? Features = null);

/// <summary>Request to update a tenant plan.</summary>
public sealed record UpdateTenantPlanRequest(
    string Name,
    string? Description,
    decimal? Price,
    string? Currency,
    string? BillingCycle,
    string? PaymentMode,
    int? TrialDays,
    int? SortOrder,
    bool? IsDefault,
    bool? IsActive);

/// <summary>Request to add/update a feature on a plan.</summary>
public sealed record CreatePlanFeatureRequest(
    string FeatureKey,
    string Value,
    bool IsIncluded = true);

// ═══════════════════════════════════════════════════════════════
// User Subscription Requests
// ═══════════════════════════════════════════════════════════════

/// <summary>Admin assigns a user to a plan.</summary>
public sealed record AssignUserPlanRequest(
    string UserId,
    string TenantPlanId);

/// <summary>Change a user's plan (upgrade/downgrade).</summary>
public sealed record ChangeUserPlanRequest(
    string NewTenantPlanId);

// ═══════════════════════════════════════════════════════════════
// User Plan Override Requests
// ═══════════════════════════════════════════════════════════════

/// <summary>Set a per-user feature override.</summary>
public sealed record SetUserPlanOverrideRequest(
    string UserId,
    string FeatureKey,
    string Value,
    string? Reason,
    DateTime? ExpiresAt);

// ═══════════════════════════════════════════════════════════════
// Stripe Connect Onboarding Requests
// ═══════════════════════════════════════════════════════════════

/// <summary>Start Stripe Connect onboarding for a tenant.</summary>
public sealed record StartOnboardingRequest(
    string? Email,
    string? BusinessName,
    string? BusinessType,
    string? Country);

/// <summary>Update tenant payment mode.</summary>
public sealed record UpdatePaymentModeRequest(
    string PaymentMode);

// ═══════════════════════════════════════════════════════════════
// Checkout Requests
// ═══════════════════════════════════════════════════════════════

/// <summary>User creates checkout session for a plan.</summary>
public sealed record CreateUserCheckoutRequest(
    string TenantPlanId,
    string? SuccessUrl,
    string? CancelUrl);

/// <summary>Platform admin creates checkout for tenant subscription.</summary>
public sealed record CreatePlatformCheckoutRequest(
    string TenantId,
    string EditionId,
    string? PromoCode,
    string? SuccessUrl,
    string? CancelUrl);
