namespace Core.Application.DTOs;

// ═══════════════════════════════════════════════════════════════
//  WEBHOOK RESPONSES
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Full webhook subscription detail (for detail page).
/// </summary>
public sealed record WebhookSubscriptionResponse(
    string Id,
    string Scope,
    string? TenantId,
    string? TenantName,
    bool IncludeChildren,
    string Url,
    string? Description,
    string[] Events,
    bool IsActive,
    string Secret,
    bool HasPreviousSecret,
    DateTime? PreviousSecretExpiresAt,
    int MaxRetries,
    int ConsecutiveFailures,
    int MaxConsecutiveFailures,
    DateTime? LastDeliveryAt,
    string? LastDeliveryStatus,
    long TotalDeliveries,
    long SuccessfulDeliveries,
    long FailedDeliveries,
    double SuccessRate,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

/// <summary>
/// Webhook subscription list item (for table view).
/// </summary>
public sealed record WebhookSubscriptionListItem(
    string Id,
    string Scope,
    string? TenantName,
    bool IncludeChildren,
    string Url,
    string? Description,
    string[] Events,
    bool IsActive,
    DateTime? LastDeliveryAt,
    string? LastDeliveryStatus,
    long TotalDeliveries,
    long SuccessfulDeliveries,
    long FailedDeliveries,
    double SuccessRate
);

/// <summary>
/// Paginated list of webhook subscriptions.
/// </summary>
public sealed record WebhookSubscriptionListResponse(
    IReadOnlyList<WebhookSubscriptionListItem> Items,
    int TotalCount,
    int Page,
    int PageSize
);

/// <summary>
/// Single delivery log entry — enhanced with persistent retry fields.
/// </summary>
public sealed record WebhookDeliveryLogResponse(
    string Id,
    string EventDeliveryId,
    string EventType,
    string RequestUrl,
    string? RequestHeaders,
    string PayloadJson,
    int HttpStatusCode,
    string? ResponseBody,
    string? ErrorMessage,
    string Status,
    DateTime? NextRetryAt,
    int MaxAttempts,
    int AttemptNumber,
    double LatencyMs,
    bool IsSuccess,
    DateTime CreatedAt
);

/// <summary>
/// Paginated delivery logs.
/// </summary>
public sealed record WebhookDeliveryLogListResponse(
    IReadOnlyList<WebhookDeliveryLogResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);

/// <summary>
/// Aggregate delivery statistics for a subscription.
/// </summary>
public sealed record WebhookDeliveryStatsResponse(
    long TotalDeliveries,
    long Successful,
    long Failed,
    double SuccessRate,
    double AvgLatencyMs,
    int ConsecutiveFailures
);

/// <summary>
/// A single available webhook event type.
/// Explicit properties ensure System.Text.Json serializes correctly.
/// </summary>
public sealed class WebhookEventTypeItem
{
    [System.Text.Json.Serialization.JsonPropertyName("key")]
    public string Key { get; init; }

    [System.Text.Json.Serialization.JsonPropertyName("category")]
    public string Category { get; init; }

    [System.Text.Json.Serialization.JsonPropertyName("description")]
    public string Description { get; init; }

    public WebhookEventTypeItem(string key, string category, string description)
    {
        Key = key;
        Category = category;
        Description = description;
    }
}

// ═══════════════════════════════════════════════════════════════
//  WEBHOOK ANALYTICS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Full analytics response for a single webhook subscription.
/// </summary>
public sealed record WebhookAnalyticsResponse(
    double SuccessRate,
    double AvgLatencyMs,
    double P95LatencyMs,
    int TotalEvents,
    int DeliveredEvents,
    int FailedEvents,
    int DeadLetteredCount,
    int RetryingCount,
    IReadOnlyList<DailyDeliveryStatsDto> DailyStats
);

/// <summary>
/// Daily delivery statistics for chart data.
/// </summary>
public sealed record DailyDeliveryStatsDto(
    string Date,
    int Total,
    int Delivered,
    int Failed,
    double AvgLatencyMs
);

/// <summary>
/// System-wide health summary across all webhook subscriptions.
/// </summary>
public sealed record WebhookHealthSummaryResponse(
    int ActiveEndpoints,
    int DisabledEndpoints,
    int AutoDisabledEndpoints,
    double SystemSuccessRate,
    int Last24hTotal,
    int Last24hDelivered,
    int Last24hFailed,
    int TotalDeadLettered,
    int TotalRetrying,
    double AvgLatencyMs
);

// ═══════════════════════════════════════════════════════════════
//  WEBHOOK REQUESTS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Create a new webhook subscription.
/// Secret is auto-generated server-side.
/// </summary>
public sealed record CreateWebhookRequest(
    string Url,
    string? Description,
    string[] Events,
    bool IncludeChildren = false,
    int MaxRetries = 3,
    int MaxConsecutiveFailures = 10
);

/// <summary>
/// Update an existing webhook subscription.
/// </summary>
public sealed record UpdateWebhookRequest(
    string? Url,
    string? Description,
    string[]? Events,
    bool? IncludeChildren,
    int? MaxRetries,
    int? MaxConsecutiveFailures
);

/// <summary>
/// Request body for bulk toggle operations.
/// </summary>
public sealed record BulkToggleWebhookRequest(
    bool IsActive
);
