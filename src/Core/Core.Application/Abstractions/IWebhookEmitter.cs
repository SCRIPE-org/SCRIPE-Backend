namespace Core.Application.Abstractions;

/// <summary>
/// Marker interface for commands that should dispatch a webhook event
/// after successful execution. The WebhookDispatchBehavior pipeline
/// handles dispatch automatically.
///
/// Usage:
///   public sealed record CreateAdminCommand(...) : ICommand&lt;string&gt;, IWebhookEmitter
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
