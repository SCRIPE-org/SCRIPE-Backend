using Core.Application.Abstractions;

namespace Core.Application;

/// <summary>
/// Declares webhook event types owned by the Core infrastructure.
/// These aren't module-specific — they cover cross-cutting concerns
/// like notifications, email delivery, audit trails, and webhook testing.
/// </summary>
internal static class WebhookEventCatalog
{
    public static void Register(IWebhookEventRegistry registry)
    {
        registry.Register("notification.sent", "Notification", "Notification dispatched");
        registry.Register("email.sent", "Email", "Email successfully delivered");
        registry.Register("email.failed", "Email", "Email permanently failed");
        registry.Register("audit.action", "Audit", "Any auditable action occurred");
        registry.Register("webhook.test", "Webhook", "Test ping dispatched");
    }
}
