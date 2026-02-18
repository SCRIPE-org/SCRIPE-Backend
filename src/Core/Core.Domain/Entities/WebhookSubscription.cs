using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// A webhook subscription — defines an external endpoint that receives
/// HTTP POST events when things happen in NEXORA.
/// Scope: TenantId=null → System (all tenants), TenantId=X → tenant-scoped.
/// Secured with HMAC-SHA256 signing.
/// </summary>
public class WebhookSubscription : AuditableEntity<Guid>
{
    /// <summary>
    /// Owning tenant. Null = System scope (receives events from ALL tenants).
    /// When set, only events from that tenant (and optionally children) are delivered.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// When true AND TenantId is set, events from child tenants
    /// (in the hierarchy) are also delivered. Ignored for System scope.
    /// </summary>
    public bool IncludeChildren { get; set; }

    /// <summary>
    /// System-level webhooks have no owning tenant — they receive ALL events.
    /// </summary>
    public bool IsSystemScope => TenantId is null;

    // ─── Configuration ────────────────────────────────────────────────

    /// <summary>
    /// Target URL. Must be HTTPS in production.
    /// </summary>
    [Required]
    [MaxLength(2048)]
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable label for this subscription.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Event types this subscription listens for.
    /// Stored as JSON array, e.g. ["admin.created", "tenant.updated"].
    /// </summary>
    public string[] Events { get; set; } = [];

    // ─── Signing / Security ───────────────────────────────────────────

    /// <summary>
    /// Current HMAC-SHA256 signing secret (64-char hex).
    /// Used to sign payloads so receivers can verify authenticity.
    /// </summary>
    [Required]
    [MaxLength(128)]
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// Previous signing secret — kept valid during rotation grace period.
    /// Receivers can verify with either secret during the transition window.
    /// </summary>
    [MaxLength(128)]
    public string? PreviousSecret { get; set; }

    /// <summary>
    /// When the previous secret expires (24h after rotation).
    /// After this time, only the current Secret is valid.
    /// </summary>
    public DateTime? PreviousSecretExpiresAt { get; set; }

    // ─── Retry / Circuit Breaker ──────────────────────────────────────

    /// <summary>
    /// Maximum number of retry attempts per delivery (default: 3).
    /// Exponential backoff: 5s → 30s → 5min.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Rolling count of consecutive failed deliveries.
    /// Reset to 0 on any successful delivery.
    /// </summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>
    /// After this many consecutive failures, the subscription is
    /// automatically disabled (IsActive → false). Default: 10.
    /// </summary>
    public int MaxConsecutiveFailures { get; set; } = 10;

    // ─── Statistics ───────────────────────────────────────────────────

    /// <summary>
    /// Timestamp of the most recent delivery attempt.
    /// </summary>
    public DateTime? LastDeliveryAt { get; set; }

    /// <summary>
    /// Human-readable status of the last delivery, e.g. "200 OK", "Timeout".
    /// </summary>
    [MaxLength(200)]
    public string? LastDeliveryStatus { get; set; }

    /// <summary>
    /// Total lifetime delivery attempts for this subscription.
    /// </summary>
    public long TotalDeliveries { get; set; }

    /// <summary>
    /// Total successful deliveries (HTTP 2xx).
    /// </summary>
    public long SuccessfulDeliveries { get; set; }

    /// <summary>
    /// Total failed deliveries (non-2xx or network error).
    /// </summary>
    public long FailedDeliveries { get; set; }
}
