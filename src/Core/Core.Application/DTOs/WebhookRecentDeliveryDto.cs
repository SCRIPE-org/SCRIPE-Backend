namespace Core.Application.DTOs;

/// <summary>
/// Cross-endpoint recent webhook delivery attempt row for the command center.
/// Strictly omits request headers, payloads, response bodies, and raw URL query strings.
/// </summary>
public sealed record WebhookRecentDeliveryDto(
    string Id,
    string SubscriptionId,
    string? EndpointName,
    string EndpointUrlHost,
    string EventType,
    string Status,
    int HttpStatusCode,
    int AttemptNumber,
    int MaxAttempts,
    double LatencyMs,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime CreatedAt
);
