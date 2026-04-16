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
    private readonly ConcurrentBag<WebhookEventTypeItem> _events = [];

    /// <inheritdoc />
    public void Register(string key, string category, string descriptionEn)
    {
        // Prevent duplicate registrations
        if (_events.Any(e => e.Key == key))
            return;

        _events.Add(new WebhookEventTypeItem(key, category, descriptionEn));
    }

    /// <inheritdoc />
    public IReadOnlyList<WebhookEventTypeItem> GetAll()
    {
        return _events
            .OrderBy(e => e.Category)
            .ThenBy(e => e.Key)
            .ToList()
            .AsReadOnly();
    }
}
