using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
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
    string AdminEmail, // Required — for account setup email
    string? AdminUsername, // null = auto-generate "{code}_admin", otherwise = "{code}_{input}"
    // Step 3: Edition & Billing (EditionId is REQUIRED — even for free editions)
    string EditionId, // Encrypted edition ID — REQUIRED
    string? SubscriptionType, // Monthly/Yearly/Lifetime/Trial (null = edition default)
    string? Currency, // USD, EUR, etc. (null = USD)
    string? PromotionId, // Encrypted promotion ID
    string? PromoCode, // Promo code string
    bool SkipPayment = false, // Admin override — activates subscription without payment
    // Step 4: Custom Negotiated Price (enterprise/contact-sales deals)
    decimal? NegotiatedAmount = null, // Custom deal price; null = use standard edition price
    string? NegotiatedCurrency = null, // Currency for the negotiated amount; null = falls back to Currency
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
) : ICommand<CreateTenantResult>, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a tenant is created.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "Admin:", "Roles:", "Permissions:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "tenant.created";
}
