namespace Core.Application.Abstractions;

/// <summary>
/// Marker interface for commands that should dispatch a webhook event
/// after successful execution. The WebhookDispatchBehavior pipeline
/// handles dispatch automatically.
///
/// Usage:
///   public sealed record CreateAdminCommand(...) : IRequest<Result>&lt;string&gt;, IWebhookEmitter
///   {
///       public string WebhookEventType => "admin.created";
///   }
/// </summary>
public interface IWebhookEmitter
{
    /// <summary>
    /// The webhook event type key, e.g. "admin.created".
    /// Must match a key registered in IWebhookEventRegistry.
    /// </summary>
    string WebhookEventType { get; }
}

/// <summary>
/// Extended emitter for commands where the event type depends on runtime data.
/// Example: SetAdminActiveCommand emits "admin.blocked" or "admin.unblocked"
/// depending on the IsActive property.
/// </summary>
public interface IWebhookEmitterDynamic
{
    /// <summary>
    /// Resolve the webhook event type from command properties at runtime.
    /// </summary>
    string ResolveWebhookEventType();
}

/// <summary>
/// Commands implement this to declare the AFFECTED tenant for webhook dispatch.
/// When present, WebhookDispatchBehavior uses this instead of ICurrentUser.TenantId.
/// This ensures correct scoping when a superadmin acts on behalf of a tenant.
/// </summary>
public interface IWebhookTenantContext
{
    /// <summary>
    /// The tenant ID that the webhook event should be attributed to.
    /// Null = platform-level event (no tenant scope).
    /// </summary>
    Guid? WebhookTenantId { get; }
}
