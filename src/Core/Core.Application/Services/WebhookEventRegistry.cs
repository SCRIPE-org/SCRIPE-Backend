using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.DTOs;

namespace Core.Application.Services;

/// <summary>
/// Thread-safe singleton registry for webhook event types.
/// Modules call Register() during DI startup to declare their events.
/// </summary>
public sealed class WebhookEventRegistry : IWebhookEventRegistry
{
    private readonly ConcurrentDictionary<string, WebhookEventTypeItem> _events = new(
        StringComparer.OrdinalIgnoreCase
    );

    /// <inheritdoc />
    public void Register(string key, string category, string descriptionEn)
    {
        var samplePayload = WebhookSamplePayloadCatalog.GetForEvent(key, category);
        _events.TryAdd(key, new WebhookEventTypeItem(key, category, descriptionEn, samplePayload));
    }

    /// <inheritdoc />
    public IReadOnlyList<WebhookEventTypeItem> GetAll()
    {
        return _events.Values.OrderBy(e => e.Category).ThenBy(e => e.Key).ToList().AsReadOnly();
    }
}
