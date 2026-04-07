using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

// ═══════════════════════════════════════════════════════════════
// Tenant Plan Commands
// ═══════════════════════════════════════════════════════════════

/// <summary>Create a new plan for a tenant.</summary>
public sealed record CreateTenantPlanCommand(
    string TenantId,
    string Name,
    string? Description,
    decimal Price,
    string? Currency,
    string? BillingCycle,
    string? PaymentMode,
    int? TrialDays,
    int SortOrder,
    bool IsDefault,
    List<CreatePlanFeatureRequest>? Features
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

/// <summary>Update an existing tenant plan.</summary>
public sealed record UpdateTenantPlanCommand(
    string Id,
    string Name,
    string? Description,
    decimal? Price,
    string? Currency,
    string? BillingCycle,
    string? PaymentMode,
    int? TrialDays,
    int? SortOrder,
    bool? IsDefault,
    bool? IsActive
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

/// <summary>Delete a tenant plan (soft delete).</summary>
public sealed record DeleteTenantPlanCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

/// <summary>Set features on a plan.</summary>
public sealed record SetPlanFeaturesCommand(
    string PlanId,
    List<CreatePlanFeatureRequest> Features
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
}

// ═══════════════════════════════════════════════════════════════
// User Subscription Commands
// ═══════════════════════════════════════════════════════════════

/// <summary>Assign a user to a plan (admin action).</summary>
public sealed record AssignUserToPlanCommand(
    string TenantId,
    string UserId,
    string TenantPlanId
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}

/// <summary>Change a user's plan (upgrade/downgrade).</summary>
public sealed record ChangeUserPlanCommand(
    string SubscriptionId,
    string NewTenantPlanId
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}

/// <summary>Cancel a user's subscription.</summary>
public sealed record CancelUserSubscriptionCommand(
    string SubscriptionId,
    string? Reason
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}

// ═══════════════════════════════════════════════════════════════
// User Plan Override Commands
// ═══════════════════════════════════════════════════════════════

/// <summary>Set a per-user feature override.</summary>
public sealed record SetUserPlanOverrideCommand(
    string TenantId,
    string UserId,
    string FeatureKey,
    string Value,
    string? Reason,
    DateTime? ExpiresAt
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserFeatures:"];
}

/// <summary>Remove a per-user feature override.</summary>
public sealed record RemoveUserPlanOverrideCommand(
    string OverrideId
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["UserFeatures:"];
}

// ═══════════════════════════════════════════════════════════════
// Invoice Commands
// ═══════════════════════════════════════════════════════════════

/// <summary>Generate an invoice for a subscription period.</summary>
public sealed record GenerateInvoiceCommand(
    string TenantId,
    string? SubscriptionId,
    string? UserSubscriptionId
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Invoices:"];
}

/// <summary>Mark an invoice as paid.</summary>
public sealed record MarkInvoicePaidCommand(
    string InvoiceId,
    decimal PaidAmount,
    string? PaymentReference
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Invoices:"];
}

/// <summary>Void an invoice.</summary>
public sealed record VoidInvoiceCommand(string InvoiceId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Invoices:"];
}

// ═══════════════════════════════════════════════════════════════
// Stripe Connect Commands
// ═══════════════════════════════════════════════════════════════

/// <summary>Start Stripe Connect onboarding for a tenant.</summary>
public sealed record StartStripeOnboardingCommand(
    string TenantId,
    string? Email,
    string? BusinessName,
    string? BusinessType,
    string? Country
) : ICommand<string>; // Returns onboarding URL

/// <summary>Update a tenant's payment mode.</summary>
public sealed record UpdatePaymentModeCommand(
    string TenantId,
    string PaymentMode
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["PaymentConfig:"];
}

// ═══════════════════════════════════════════════════════════════
// Checkout Commands (Stripe Connect)
// ═══════════════════════════════════════════════════════════════

/// <summary>Create a user checkout session for a tenant plan (Stripe Connect).</summary>
public sealed record CreateUserCheckoutSessionCommand(
    string TenantId,
    string UserId,
    string TenantPlanId,
    string? SuccessUrl,
    string? CancelUrl
) : ICommand<string>; // Returns checkout URL
