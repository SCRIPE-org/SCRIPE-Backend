using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// A webhook subscription — defines an external endpoint that receives
/// HTTP POST events when things happen in SCRIPE.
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
    /// The scoping rule for this webhook subscription.
    /// Replaces the legacy IncludeChildren and PlatformEventsOnly flags.
    /// </summary>
    public Core.Domain.Enums.WebhookScope Scope { get; set; } =
        Core.Domain.Enums.WebhookScope.TenantOnly;

    /// <summary>
    /// Computed: Is this a system-scoped webhook?
    /// </summary>
    public bool IsSystemScope => TenantId is null;

    /// <summary>
    /// Computed: Does this webhook include child tenants?
    /// </summary>
    public bool IncludesChildren => Scope == Core.Domain.Enums.WebhookScope.TenantWithChildren;

    /// <summary>
    /// Computed: Is this webhook limited to platform events only?
    /// </summary>
    public bool IsPlatformOnly => Scope == Core.Domain.Enums.WebhookScope.PlatformOnly;

    // ─── Configuration ────────────────────────────────────────────────

    /// <summary>
    /// Target URL. Must be HTTPS in production.
    /// </summary>
    [Required]
    [MaxLength(2048)]
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Immutable execution environment bound at subscription creation time.
    /// Defaults to <see cref="Core.Domain.Enums.WebhookEnvironment.Production"/> for legacy rows.
    /// </summary>
    public Core.Domain.Enums.WebhookEnvironment Environment { get; set; } =
        Core.Domain.Enums.WebhookEnvironment.Production;

    /// <summary>
    /// Optional human-friendly display name for this webhook endpoint.
    /// </summary>
    [MaxLength(100)]
    public string? Name { get; set; }

    /// <summary>
    /// Optional closed-allowlist use-case identifier for dashboard categorization.
    /// </summary>
    [MaxLength(50)]
    public string? UseCase { get; set; }

    /// <summary>
    /// Optional closed-allowlist Lucide icon identifier (ASCII only, never SVG/HTML/URL).
    /// </summary>
    [MaxLength(50)]
    public string? IconKey { get; set; }

    /// <summary>
    /// Optional closed-allowlist Nexus semantic color token (ASCII only, never raw hex/CSS).
    /// </summary>
    [MaxLength(32)]
    public string? IconColor { get; set; }

    /// <summary>
    /// Optional operational steward user ID within the owning tenant.
    /// Steward-only metadata — never grants runtime elevation during dispatch or retry.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>
    /// Human-readable label for this subscription.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Event types this subscription listens for.
    /// Stored as JSON array, e.g. ["user.created", "tenant.updated"].
    /// </summary>
    public string[] Events { get; set; } = [];

    /// <summary>
    /// When true, materializes all scope-authorized event keys from the server event catalog.
    /// Never bypasses scope or module/feature entitlements and never grants wildcard '*' to tenants.
    /// </summary>
    public bool SubscribeAllEvents { get; set; }

    /// <summary>
    /// Optional normalized lowercase ASCII tags for grouping and filtering subscriptions (max 10).
    /// </summary>
    public string[] Tags { get; set; } = [];

    // ─── Signing / Security ───────────────────────────────────────────

    /// <summary>
    /// Current HMAC-SHA256 signing secret (64-char hex).
    /// Used to sign payloads so receivers can verify authenticity.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(128)]
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// Previous signing secret — kept valid during rotation grace period.
    /// Receivers can verify with either secret during the transition window.
    /// </summary>
    [AuditRedacted]
    [MaxLength(128)]
    public string? PreviousSecret { get; set; }

    /// <summary>
    /// When the previous secret expires (24h after rotation).
    /// After this time, only the current Secret is valid.
    /// </summary>
    public DateTime? PreviousSecretExpiresAt { get; set; }

    // ─── Delivery Policy / Retry / Alerting / Circuit Breaker ─────────

    /// <summary>
    /// Per-request outbound HTTP timeout in seconds (1..60, default: 30).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Backoff strategy applied between retryable delivery failures (default: Exponential).
    /// </summary>
    public Core.Domain.Enums.WebhookRetryBackoffStrategy RetryBackoffStrategy { get; set; } =
        Core.Domain.Enums.WebhookRetryBackoffStrategy.Exponential;

    /// <summary>
    /// Initial retry backoff delay in seconds (1..300, default: 10).
    /// </summary>
    public int InitialRetryDelaySeconds { get; set; } = 10;

    /// <summary>
    /// Maximum retry backoff delay cap in seconds (10..86400, default: 1800).
    /// </summary>
    public int MaxRetryDelaySeconds { get; set; } = 1800;

    /// <summary>
    /// When true, exhausted deliveries enter DeadLettered status for manual replay.
    /// When false, exhausted deliveries terminate as Failed and are excluded from replay.
    /// </summary>
    public bool DeadLetterEnabled { get; set; } = true;

    /// <summary>
    /// Enables threshold-based failure-rate alerting metadata for this subscription.
    /// </summary>
    public bool AlertingEnabled { get; set; }

    /// <summary>
    /// Failure-rate percentage threshold for alerting (1..100, default: 5).
    /// </summary>
    public int AlertFailureRatePercent { get; set; } = 5;

    /// <summary>
    /// Rolling evaluation window in minutes for alerting (5..1440, default: 15).
    /// </summary>
    public int AlertWindowMinutes { get; set; } = 15;

    /// <summary>
    /// Maximum number of retry attempts per delivery (default: 3).
    /// Backoff spacing is governed by <see cref="RetryBackoffStrategy"/>,
    /// <see cref="InitialRetryDelaySeconds"/>, and <see cref="MaxRetryDelaySeconds"/>.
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
    // NOTE: These counters track EVENTS not individual ATTEMPTS.
    // An event that succeeds after 3 retries counts as 1 total, 1 success.
    // An event that exhausts all retries counts as 1 total, 1 failed.
    // Stats are updated only at final delivery outcome (success or dead-letter).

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
    /// Total events dispatched (not attempts — each event counts once regardless of retries).
    /// </summary>
    public long TotalDeliveries { get; set; }

    /// <summary>
    /// Events that were eventually delivered successfully (including after retries).
    /// </summary>
    public long SuccessfulDeliveries { get; set; }

    /// <summary>
    /// Events that exhausted all retry attempts and were dead-lettered.
    /// </summary>
    public long FailedDeliveries { get; set; }
}
