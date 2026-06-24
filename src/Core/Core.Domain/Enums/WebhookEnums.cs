namespace Core.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Webhook Scope component within the identity, billing, or system layers.
/// </summary>
public enum WebhookScope
{
    PlatformOnly = 0,         // System-scoped: only events with no tenant context
    AllTenants = 1,           // System-scoped: firehose — all events from all tenants + platform
    TenantOnly = 2,           // Tenant-scoped: only this tenant's events
    TenantWithChildren = 3,   // Tenant-scoped: this tenant + all descendant tenants
}

/// <summary>
/// Delivery lifecycle status for a webhook event dispatch.
///
/// Flow:
///   Pending → Delivered       (HTTP 2xx on first or any retry attempt)
///   Pending → Retrying        (failed, scheduled for next retry)
///   Retrying → Delivered      (retry succeeded)
///   Retrying → DeadLettered   (all retries exhausted)
///   DeadLettered → Retrying   (admin triggered manual replay)
/// </summary>
public enum DeliveryStatus
{
    /// <summary>Queued, not yet attempted.</summary>
    Pending = 0,

    /// <summary>Delivered successfully (HTTP 2xx received).</summary>
    Delivered = 1,

    /// <summary>Failed, scheduled for next retry.</summary>
    Retrying = 2,

    /// <summary>All retries exhausted — permanently failed, awaiting manual replay or dismiss.</summary>
    DeadLettered = 3,
}
