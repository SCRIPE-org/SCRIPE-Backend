using Core.Domain.Enums;

namespace Core.Domain.Abstractions;

/// <summary>
/// Lightweight cross-endpoint delivery projection excluding payload, headers, and response body.
/// </summary>
public sealed record WebhookRecentDeliveryRow(
    Guid Id,
    Guid SubscriptionId,
    string? EndpointName,
    string RequestUrl,
    string EventType,
    DeliveryStatus Status,
    int HttpStatusCode,
    int AttemptNumber,
    int MaxAttempts,
    double LatencyMs,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime CreatedAt
);
