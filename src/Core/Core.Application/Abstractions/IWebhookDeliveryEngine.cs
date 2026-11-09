using Core.Domain.Entities;

namespace Core.Application.Abstractions;

/// <summary>
/// Low-level HTTP delivery engine for webhooks.
///
/// Responsibilities:
///   - Execute a single HTTP POST with HMAC-SHA256 signing
///   - Record the delivery log (status code, latency, response body)
///   - Enforce SSRF protection (block private IPs)
///   - Truncate responses (max 2KB for storage)
///
/// This is extracted from WebhookService so that both the dispatch flow
/// (first attempt) and the WebhookRetryJob can share the same delivery
/// logic without duplication.
///
/// Does NOT handle retries, state transitions, or stats — that's the caller's job.
/// </summary>
public interface IWebhookDeliveryEngine
{
    /// <summary>
    /// Execute a single delivery attempt against the subscription's URL.
    /// </summary>
    /// <param name="subscription">The target subscription (URL, secret, config).</param>
    /// <param name="eventType">Event type string, e.g. "admin.created".</param>
    /// <param name="payloadJson">Pre-serialized JSON payload.</param>
    /// <param name="eventDeliveryId">Correlation ID shared across all retry attempts.</param>
    /// <param name="attemptNumber">Which attempt this is (1 = first try).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A populated WebhookDeliveryLog with IsSuccess, HttpStatusCode, LatencyMs, etc.
    /// The log is NOT persisted — caller is responsible for saving it.
    /// </returns>
    Task<WebhookDeliveryLog> DeliverAsync(
        WebhookSubscription subscription,
        string eventType,
        string payloadJson,
        Guid eventDeliveryId,
        int attemptNumber,
        Guid? eventTenantId,
        CancellationToken ct = default
    );
}
