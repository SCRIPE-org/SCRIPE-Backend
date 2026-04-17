using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// TENANT PLAN COMMANDS
// ──────────────────────────────────────────────────────────────────

/// <summary>Create a new tenant plan with optional feature definitions.</summary>
public sealed record CreateTenantPlanCommand(
    string TenantId,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string BillingCycle,
    bool IsPublic,
    int TrialDays,
    int MaxUsers,
    int SortOrder,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string RequiredFeatureName => "Entitlements.TenantPlans.Enabled";
}

/// <summary>Update an existing tenant plan (replaces feature list).</summary>
public sealed record UpdateTenantPlanCommand(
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
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features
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

// ──────────────────────────────────────────────────────────────────
// USER SUBSCRIPTION COMMANDS
// ──────────────────────────────────────────────────────────────────

/// <summary>Assign a user to a tenant plan (creates a new subscription).</summary>
public sealed record CreateUserSubscriptionCommand(
    string TenantId,
    string UserId,
    string TenantPlanId,
    bool IsAutoRenew,
    string? Notes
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
