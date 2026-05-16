using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Create a new tenant with available permissions, auto-created roles,
/// and admin user with secure account setup token.
/// </summary>
public sealed record CreateTenantCommand(
    // Step 1: Tenant Info
    string Name,
    string Code,
    string? ParentTenantId,
    string? Description,
    string? Address,
    List<string>? AvailablePermissionIds,

    // Step 2: Admin Setup
    string AdminEmail,               // Required — for payment links & account setup
    string? AdminUsername,            // null = auto-generate "{code}_admin", otherwise = "{code}_{input}"

    // Step 3: Edition & Billing
    string? EditionId,               // Encrypted edition ID
    string? SubscriptionType,        // Monthly/Yearly/Lifetime/Trial
    string? Currency,                // USD, EUR, etc.
    string? PromotionId,             // Encrypted promotion ID
    string? PromoCode,               // Promo code string
    bool SkipPayment = false         // Admin override — activates subscription without payment
) : IRequest<Result<CreateTenantResult>>, IWebhookEmitter
{
    public string WebhookEventType => "tenant.created";
}

/// <summary>
/// Result of tenant creation — includes admin info and account setup URL.
/// </summary>
public sealed record CreateTenantResult(
    string TenantId,                 // Encrypted
    string AdminId,                  // Encrypted
    string AdminUsername,             // e.g., "acme_admin"
    string AdminEmail,               // e.g., "john@acme.com"
    string AccountSetupUrl,          // Token-based setup link for password creation
    string? SubscriptionId,          // Encrypted (if edition was assigned)
    string? EditionAssignmentError = null  // Error message if edition assignment failed
);

/// <summary>
/// Update an existing tenant
/// </summary>
public sealed record UpdateTenantCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "tenant.updated";
}

/// <summary>
/// Delete a tenant (soft delete)
/// </summary>
/// <param name="Id">Encrypted tenant ID</param>
/// <param name="CascadeChildren">If true, soft delete all descendant tenants, their admins, and roles</param>
public sealed record DeleteTenantCommand(string Id, bool CascadeChildren = false) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "tenant.deleted";
}

/// <summary>
/// Update a tenant's available permissions
/// Validates that requested permissions are subset of parent's permissions (or all for system admin)
/// </summary>
/// <param name="TenantId">Encrypted tenant ID</param>
/// <param name="PermissionIds">List of encrypted permission IDs to assign</param>
public sealed record UpdateTenantPermissionsCommand(string TenantId, List<string> PermissionIds)
    : IRequest<Result>,
        IRequireFeature,
        IWebhookEmitter
{
    public string RequiredFeatureName => "Tenancy.PermissionCustomize.Enabled";
    public string WebhookEventType => "tenant.permissions_updated";
}
