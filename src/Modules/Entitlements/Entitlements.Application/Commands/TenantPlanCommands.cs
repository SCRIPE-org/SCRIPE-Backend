using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// TENANT PLAN COMMANDS (Elevated — Tier 1 parity)
// ──────────────────────────────────────────────────────────────────

/// <summary>Create a new tenant plan with optional features and pricing.</summary>
public sealed record CreateTenantPlanCommand(
    string TenantId,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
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
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features,
    IReadOnlyList<UpsertTenantPlanPriceRequest>? Prices
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string RequiredFeatureName => "Entitlements.TenantPlans.Enabled";
}

/// <summary>Update an existing tenant plan (replaces feature and price lists).</summary>
public sealed record UpdateTenantPlanCommand(
    string Id,
    string TenantId,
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
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features,
    IReadOnlyList<UpsertTenantPlanPriceRequest>? Prices
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

/// <summary>
/// Soft-delete a tenant plan.
/// Blocked if there are active subscribers — callers must migrate users first.
/// </summary>
public sealed record DeleteTenantPlanCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

/// <summary>
/// Publish a tenant plan (Draft → Published).
/// Creates a new TenantPlanVersion snapshot.
/// </summary>
public sealed record PublishTenantPlanCommand(
    string Id,
    string TenantId,
    string? ChangeNotes
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:", "TenantPlanVersions:"];
}

/// <summary>
/// Archive a tenant plan (Published → Archived).
/// No new subscriptions allowed, existing maintained.
/// </summary>
public sealed record ArchiveTenantPlanCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

// ──────────────────────────────────────────────────────────────────
// USER SUBSCRIPTION COMMANDS
// ──────────────────────────────────────────────────────────────────

/// <summary>Assign a user to a tenant plan (creates a new subscription).</summary>
public sealed record CreateUserSubscriptionCommand(
    string TenantId,
    string UserId,
    string TenantPlanId,
    string BillingCycle,
    bool IsAutoRenew,
    string? Notes,
    string? PromotionCode
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
    public string RequiredFeatureName => "Entitlements.UserSubscriptions.Enabled";
}

/// <summary>Cancel a user subscription (sets status to Cancelled).</summary>
public sealed record CancelUserSubscriptionCommand(
    string Id,
    string TenantId,
    string? Reason = null
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}

/// <summary>
/// Manually renew a user subscription (extends ExpiresAt by one billing cycle).
/// Typically used for admin-managed renewals; Stripe Connect handles automatic renewals in Phase 10.
/// </summary>
public sealed record RenewUserSubscriptionCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}

/// <summary>
/// Change a user's subscription to a different plan (upgrade/downgrade).
/// Cancels the current subscription and creates a new one on the target plan.
/// Stripe-ready: In Phase 10, this will trigger Stripe proration via the webhook.
/// </summary>
public sealed record ChangeUserPlanCommand(
    string CurrentSubscriptionId,
    string TenantId,
    string NewTenantPlanId,
    string BillingCycle,
    string? Reason = null
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}
