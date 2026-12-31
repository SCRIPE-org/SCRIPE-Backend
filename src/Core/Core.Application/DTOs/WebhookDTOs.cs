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
    string Url,
    string? Description,
    string[] Events,
    bool IsActive,
    [property: AstraFlow.Security.AstraSensitive] string Secret,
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
    DateTime? ModifiedAt,
    string? Name = null,
    string Environment = "Production",
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    string? OwnerName = null,
    string? OwnerEmail = null,
    string? OwnerInitials = null,
    int TimeoutSeconds = 30,
    string RetryBackoffStrategy = "Exponential",
    int InitialRetryDelaySeconds = 10,
    int MaxRetryDelaySeconds = 1800,
    bool DeadLetterEnabled = true,
    bool SubscribeAllEvents = false,
    string[]? Tags = null,
    bool AlertingEnabled = false,
    int AlertFailureRatePercent = 5,
    int AlertWindowMinutes = 15
);

/// <summary>
/// Webhook subscription list item (for table view).
/// </summary>
public sealed record WebhookSubscriptionListItem(
    string Id,
    string Scope,
    string? TenantName,
    string Url,
    string? Description,
    string[] Events,
    bool IsActive,
    DateTime? LastDeliveryAt,
    string? LastDeliveryStatus,
    long TotalDeliveries,
    long SuccessfulDeliveries,
    long FailedDeliveries,
    double SuccessRate,
    string? Name = null,
    string Environment = "Production",
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    string? OwnerName = null,
    string? OwnerInitials = null,
    int TimeoutSeconds = 30,
    string RetryBackoffStrategy = "Exponential",
    int InitialRetryDelaySeconds = 10,
    int MaxRetryDelaySeconds = 1800,
    bool DeadLetterEnabled = true,
    bool SubscribeAllEvents = false,
    string[]? Tags = null,
    bool AlertingEnabled = false,
    int AlertFailureRatePercent = 5,
    int AlertWindowMinutes = 15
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

    [System.Text.Json.Serialization.JsonPropertyName("samplePayloadJson")]
    public string? SamplePayloadJson { get; init; }

    public WebhookEventTypeItem(
        string key,
        string category,
        string description,
        string? samplePayloadJson = null
    )
    {
        Key = key;
        Category = category;
        Description = description;
        SamplePayloadJson = samplePayloadJson;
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
    string Scope = "tenant_only",
    int MaxRetries = 3,
    int MaxConsecutiveFailures = 10,
    string? Name = null,
    string? Environment = null,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    int TimeoutSeconds = 30,
    string RetryBackoffStrategy = "Exponential",
    int InitialRetryDelaySeconds = 10,
    int MaxRetryDelaySeconds = 1800,
    bool DeadLetterEnabled = true,
    bool SubscribeAllEvents = false,
    string[]? Tags = null,
    bool AlertingEnabled = false,
    int AlertFailureRatePercent = 5,
    int AlertWindowMinutes = 15
);

/// <summary>
/// Update an existing webhook subscription.
/// Environment is immutable after creation and intentionally omitted.
/// </summary>
public sealed record UpdateWebhookRequest(
    string? Url,
    string? Description,
    string[]? Events,
    string? Scope,
    int? MaxRetries,
    int? MaxConsecutiveFailures,
    string? Name = null,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    int? TimeoutSeconds = null,
    string? RetryBackoffStrategy = null,
    int? InitialRetryDelaySeconds = null,
    int? MaxRetryDelaySeconds = null,
    bool? DeadLetterEnabled = null,
    bool? SubscribeAllEvents = null,
    string[]? Tags = null,
    bool? AlertingEnabled = null,
    int? AlertFailureRatePercent = null,
    int? AlertWindowMinutes = null
);

/// <summary>
/// Request body for bulk toggle operations.
/// </summary>
public sealed record BulkToggleWebhookRequest(bool IsActive);

// ═══════════════════════════════════════════════════════════════
//  WEBHOOK FLAGSHIP DASHBOARD & OWNER OPTIONS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Non-PII operational steward option eligible for webhook ownership assignment.
/// Intentionally omits email addresses.
/// </summary>
public sealed record WebhookOwnerOptionDto(string UserId, string DisplayName, string Initials);

/// <summary>
/// Aggregated zero-secret webhook dashboard summary scoped to the caller's tenant boundary.
/// Field names match the frontend <c>WebhookDashboardMapper</c> contract 1:1.
/// </summary>
public sealed record WebhookDashboardSummaryResponse(
    int Days,
    int TotalEndpoints,
    int ActiveEndpoints,
    int DisabledEndpoints,
    int AutoDisabledEndpoints,
    long TotalDeliveriesPeriod,
    long PreviousPeriodDeliveries,
    double? DeltaPct,
    long DeliveredCount,
    long FailedCount,
    int DeadLetteredCount,
    int RetryingCount,
    double SuccessRatePct,
    double AvgLatencyMs,
    IReadOnlyList<WebhookDailyTrendPoint> DailyTrend,
    IReadOnlyList<WebhookTopEndpointItem> TopEndpoints,
    IReadOnlyList<WebhookEndpointUsageItem> PerEndpointUsage,
    IReadOnlyList<string> AutoDisabledIds,
    int TotalEventSubscriptions = 0,
    double P95LatencyMs = 0.0,
    double? SuccessRateDeltaPp = null,
    double? FailedDeltaPct = null,
    int? ActiveEndpointsDelta = null
);

/// <summary>Daily gap-filled delivery trend bucket.</summary>
public sealed record WebhookDailyTrendPoint(
    string Date,
    long Total,
    long Delivered,
    long Failed,
    double AvgLatencyMs
);

/// <summary>Ranked webhook endpoint usage item exposing canonical scheme://host[:port] only.</summary>
public sealed record WebhookTopEndpointItem(
    string Id,
    string? Name,
    string UrlHost,
    string? Description,
    string Environment,
    string? UseCase,
    string? IconKey,
    string? IconColor,
    long DeliveriesInPeriod,
    long DeliveredCount,
    long FailedCount,
    double SuccessRatePct,
    double SharePct,
    bool IsAutoDisabled
);

/// <summary>Per-endpoint delivery summary row used by list table meters.</summary>
public sealed record WebhookEndpointUsageItem(
    string SubscriptionId,
    long DeliveriesInPeriod,
    double SuccessRatePct,
    long FailedCount,
    int ConsecutiveFailures,
    bool IsAutoDisabled
);
