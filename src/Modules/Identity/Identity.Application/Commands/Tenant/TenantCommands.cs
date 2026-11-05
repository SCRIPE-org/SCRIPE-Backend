using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
using Core.Application.Idempotency;
namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Create a new tenant with auto-created roles, admin user, and edition subscription.
/// Permissions are sourced exclusively from the assigned edition's features — no manual selection.
/// Edition is REQUIRED even for free tiers — a tenant with no edition has no permissions.
/// </summary>
public sealed record CreateTenantCommand(
    // Step 1: Tenant Info
    string Name,
    string Code,
    string? ParentTenantId,
    string? Description,
    string? Address,
    // NOTE: AvailablePermissionIds removed — permissions flow from edition features via SubscriptionChangedEvent.

    // Step 2: Admin Setup
    string AdminEmail,               // Required — for account setup email
    string? AdminUsername,           // null = auto-generate "{code}_admin", otherwise = "{code}_{input}"

    // Step 3: Edition & Billing (EditionId is REQUIRED — even for free editions)
    string EditionId,                // Encrypted edition ID — REQUIRED
    string? SubscriptionType,        // Monthly/Yearly/Lifetime/Trial (null = edition default)
    string? Currency,                // USD, EUR, etc. (null = USD)
    string? PromotionId,             // Encrypted promotion ID
    string? PromoCode,               // Promo code string
    bool SkipPayment = false,        // Admin override — activates subscription without payment

    // Step 4: Custom Negotiated Price (enterprise/contact-sales deals)
    decimal? NegotiatedAmount = null,   // Custom deal price; null = use standard edition price
    string? NegotiatedCurrency = null,  // Currency for the negotiated amount; null = falls back to Currency

    // Step 5: Geographic Location & Timezone (Approach 1)
    string? CountryCode = null,
    string? TimeZone = null,

    // Step 6: Operational Archetype / Organization Category (Option B)
    string? OrganizationType = null,

    // Step 7: Administrator Profile (Option A)
    string? AdminFirstName = null,
    string? AdminLastName = null,
    string? AdminPhoneNumber = null,

    // Step 8: Administrator Custom Field Values
    Dictionary<string, object?>? AdminCustomFieldValues = null,

    // Step 9: Orchestrate edition assignment + compensating rollback inside handler when requested
    bool AssignEditionOnCreate = false
) : ICommand<CreateTenantResult>, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "tenant.created";
}

/// <summary>
/// Result of tenant creation — includes admin info and account setup URL.
/// SubscriptionId is always populated (edition is required).
/// EditionAssignmentError is set if the Saga step 2 failed — admin can retry from subscription tab.
/// </summary>
public sealed record CreateTenantResult(
    string TenantId,                 // Encrypted
    string AdminId,                  // Encrypted
    string AdminUsername,            // e.g., "acme_admin"
    string AdminEmail,               // e.g., "john@acme.com"
    string AccountSetupUrl,          // Token-based setup link for password creation
    string? SubscriptionId,          // Encrypted subscription ID (null only if Saga step 2 failed)
    string? EditionAssignmentError = null  // Set when edition assignment Saga step fails (non-fatal)
);

/// <summary>
/// Update an existing tenant
/// </summary>
public sealed record UpdateTenantCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive,
    string? CountryCode = null,
    string? TimeZone = null
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Tenant:"];
    public string WebhookEventType => "tenant.updated";
}

/// <summary>
/// Delete a tenant (soft delete)
/// </summary>
/// <param name="Id">Encrypted tenant ID</param>
/// <param name="CascadeChildren">If true, soft delete all descendant tenants, their admins, and roles</param>
/// <summary>
/// Represents the DeleteTenantCommand type.
/// </summary>
public sealed record DeleteTenantCommand(string Id, bool CascadeChildren = false) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Tenant:"];
    public string WebhookEventType => "tenant.deleted";
}

/// <summary>
/// Update a tenant's available permissions
/// Validates that requested permissions are subset of parent's permissions (or all for system admin)
/// </summary>
/// <param name="TenantId">Encrypted tenant ID</param>
/// <param name="PermissionIds">List of encrypted permission IDs to assign</param>
/// <summary>
/// Represents the UpdateTenantPermissionsCommand type.
/// </summary>
public sealed record UpdateTenantPermissionsCommand(string TenantId, List<string> PermissionIds)
    : ICommand,
        IRequireFeature,
        IWebhookEmitter,
        IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Tenant:"];
    public string RequiredFeatureName => "Tenancy.PermissionCustomize.Enabled";
    public string WebhookEventType => "tenant.permissions_updated";
}
