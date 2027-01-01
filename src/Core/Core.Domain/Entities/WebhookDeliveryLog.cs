using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Core.Domain.Entities;

/// <summary>
/// Immutable audit log for a single webhook delivery attempt.
/// Each retry creates a new log entry with an incremented AttemptNumber.
///
/// The EventDeliveryId groups all retry attempts for the same dispatch,
/// enabling receivers to deduplicate and the UI to correlate retries.
/// </summary>
public class WebhookDeliveryLog
{
    /// <summary>
    /// Unique delivery ID — per-attempt identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The subscription this delivery belongs to.
    /// </summary>
    public Guid SubscriptionId { get; set; }

    /// <summary>
    /// Denormalized owning tenant identifier mirrored from <see cref="WebhookSubscription.TenantId"/>
    /// for direct B-tree indexed Row-Level Security enforcement without joining subscriptions.
    /// Null means a platform-owned subscription delivery log.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Correlation ID — same for all retry attempts of a single event dispatch.
    /// Enables receivers to deduplicate retries. Sent as X-Webhook-Delivery header.
    /// Encrypted via IIdEncryptionService when exposed in API responses.
    /// </summary>
    public Guid EventDeliveryId { get; set; }

    /// <summary>
    /// The tenant that this event was attributed to (the SUBJECT tenant, not the actor).
    /// Null = platform-level event. Enables tenant-filtered delivery log queries.
    /// </summary>
    public Guid? EventTenantId { get; set; }

    // ─── Event Data ───────────────────────────────────────────────────

    /// <summary>
    /// Event type string, e.g. "user.created", "tenant.updated".
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string EventType { get; set; } = string.Empty;

    /// <summary>
    /// Serialized JSON payload that was sent.
    /// </summary>
    [Required]
    public string PayloadJson { get; set; } = string.Empty;

    // ─── Request ──────────────────────────────────────────────────────

    /// <summary>
    /// The URL the request was sent to.
    /// </summary>
    [Required]
    [MaxLength(2048)]
    public string RequestUrl { get; set; } = string.Empty;

    /// <summary>
    /// JSON object of sent request headers (excluding the secret).
    /// </summary>
    public string? RequestHeaders { get; set; }

    // ─── Response ─────────────────────────────────────────────────────

    /// <summary>
    /// HTTP status code received. 0 = network error / timeout.
    /// </summary>
    public int HttpStatusCode { get; set; }

    /// <summary>
    /// First 2KB of the response body (truncated for storage safety).
    /// </summary>
    [MaxLength(2048)]
    public string? ResponseBody { get; set; }

    /// <summary>
    /// Exception message when the request itself failed (DNS, timeout, etc.).
    /// </summary>
    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    // ─── Delivery Lifecycle ──────────────────────────────────────────

    /// <summary>
    /// Delivery lifecycle status: Pending → Delivered | Retrying → DeadLettered.
    /// </summary>
    public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;

    /// <summary>
    /// When the next retry should be attempted. Null = no retry scheduled.
    /// Only relevant when Status = Retrying.
    /// </summary>
    public DateTime? NextRetryAt { get; set; }

    /// <summary>
    /// Maximum attempts for this delivery (initial + retries).
    /// Copied from subscription at dispatch time so changing subscription config
    /// doesn't affect in-flight deliveries.
    /// </summary>
    public int MaxAttempts { get; set; } = 4;

    // ─── Metrics ──────────────────────────────────────────────────────

    /// <summary>
    /// Which attempt this is: 1 = first try, 2+ = retries.
    /// </summary>
    public int AttemptNumber { get; set; }

    /// <summary>
    /// Round-trip time in milliseconds.
    /// </summary>
    public double LatencyMs { get; set; }

    /// <summary>
    /// Whether this delivery attempt was successful (HTTP 2xx).
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// When this delivery attempt was made.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Transient, non-persisted <c>Retry-After</c> duration parsed from HTTP <c>429</c>
    /// responses so retry scheduling honors bounded server backoff without adding a DB column.
    /// </summary>
    [NotMapped]
    public TimeSpan? RetryAfterHint { get; set; }

    // ─── Navigation ───────────────────────────────────────────────────

    public WebhookSubscription Subscription { get; set; } = null!;
}
