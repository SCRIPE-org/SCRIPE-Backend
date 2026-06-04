using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// Centralized registry for all available webhook event types.
/// Modules register their events during DI startup.
/// The UI queries this registry to show available events in the subscription form.
/// </summary>
public interface IWebhookEventRegistry
{
    /// <summary>
    /// Register a new webhook event type.
    /// </summary>
    /// <param name="key">Event type key, e.g. "admin.created"</param>
    /// <param name="category">Grouping category, e.g. "Admin", "Billing"</param>
    /// <param name="descriptionEn">English description for UI display</param>
    void Register(string key, string category, string descriptionEn);

    /// <summary>
    /// Get all registered webhook event types, ordered by category then key.
    /// </summary>
    IReadOnlyList<WebhookEventTypeItem> GetAll();
}
