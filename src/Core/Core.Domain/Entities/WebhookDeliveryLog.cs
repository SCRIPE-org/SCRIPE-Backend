using System.ComponentModel.DataAnnotations;

namespace Core.Domain.Entities;

/// <summary>
/// Immutable audit log for a single webhook delivery attempt.
/// Each retry creates a new log entry with an incremented AttemptNumber.
/// The Id doubles as the X-Webhook-Delivery header for idempotency.
/// </summary>
public class WebhookDeliveryLog
{
    /// <summary>
    /// Unique delivery ID — also sent as X-Webhook-Delivery header
    /// so receivers can deduplicate.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The subscription this delivery belongs to.
    /// </summary>
    public Guid SubscriptionId { get; set; }

    // ─── Event Data ───────────────────────────────────────────────────

    /// <summary>
    /// Event type string, e.g. "admin.created", "tenant.updated".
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
    /// Whether this delivery was successful (HTTP 2xx).
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// When this delivery attempt was made.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    // ─── Navigation ───────────────────────────────────────────────────

    public WebhookSubscription Subscription { get; set; } = null!;
}
