namespace Core.Application.Abstractions;

/// <summary>
/// Service abstraction for dispatching webhook events to subscribers.
/// Implementation queues background deliveries — it never blocks the caller.
/// </summary>
public interface IWebhookService
{
    /// <summary>
    /// Dispatch a webhook event to all active subscribers matching the event type.
    /// Each subscriber receives an independent background delivery job.
    /// </summary>
    /// <param name="eventType">Event type string, e.g. "user.created".</param>
    /// <param name="payload">Payload object to serialize as JSON.</param>
    /// <param name="tenantId">Optional tenant scope — only subscribers in this tenant receive the event.</param>
    /// <param name="ct">Cancellation token.</param>
    Task DispatchAsync(
        string eventType,
        object payload,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Send a synchronous test ping to a specific subscription.
    /// Returns the result immediately for UI feedback.
    /// </summary>
    /// <param name="subscriptionId">Subscription to test.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<WebhookTestResult> TestAsync(Guid subscriptionId, CancellationToken ct = default);

    /// <summary>
    /// Send a synchronous signed test delivery for an optional registered event type and payload.
    /// Defaults to the standard <c>webhook.test</c> ping when <paramref name="eventType"/> is null.
    /// </summary>
    Task<WebhookTestResult> TestAsync(
        Guid subscriptionId,
        string? eventType,
        string? payloadJson,
        CancellationToken ct = default
    ) => TestAsync(subscriptionId, ct);
}

/// <summary>
/// Result of a test ping delivery.
/// </summary>
public sealed record WebhookTestResult(
    bool IsSuccess,
    int StatusCode,
    double LatencyMs,
    string? ResponsePreview,
    string? ErrorMessage
);
