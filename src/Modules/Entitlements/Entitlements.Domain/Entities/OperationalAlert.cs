using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Dead-letter table for operational alerts that require human review.
/// Every alert also triggers an ops email via the email outbox (G11/U17).
///
/// Alert types v1:
///   WebhookDeadLetter           — permanently-unprocessable webhook event
///   StaleSessionCompleted       — stale/non-current checkout session completed (R3)
///   PromoFirstTimeViolation     — FirstTimeOnly promo redeemed by a returning email (R12)
///   PermissionSyncFailed        — SubscriptionChangedEvent permission sync failed after retry
///   PromoSyncFailed             — Stripe promo sync failed after retries
///   ReaperSkippedPaidSignup     — reaper found completed Stripe session — skipped, handed to sweep (R8)
///
/// Admin panel: list + acknowledge/resolve, RecommendedAction shown inline (U17).
/// </summary>
public class OperationalAlert : AuditableEntity<Guid>
{
    // â”€â”€ Classification â”€â”€

    /// <summary>
    /// Alert type identifier (one of the v1 types listed in the summary).
    /// Allows admin panel filtering and runbook lookup.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Type { get; set; } = string.Empty;

    /// <summary>Severity: 1=Info, 2=Warning, 3=Error, 4=Critical.</summary>
    public int Severity { get; set; } = 3;

    // â”€â”€ Content â”€â”€

    /// <summary>Short human-readable title for the alert list view.</summary>
    [Required]
    [MaxLength(300)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Detailed description of what happened (context, identifiers, etc.).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? Detail { get; set; }

    /// <summary>
    /// Runbook action shown inline in the admin panel (U17).
    /// Should be actionable: "Review tenant X; promo Y was redeemed before by this email."
    /// </summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(1000)]
    public string? RecommendedAction { get; set; }

    /// <summary>
    /// Raw JSON payload for debugging — e.g., the full Stripe event body.
    /// Null when not applicable.
    /// </summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string? PayloadJson { get; set; }

    // â”€â”€ Lifecycle â”€â”€

    /// <summary>Current status of this alert.</summary>
    public AlertStatus Status { get; set; } = AlertStatus.Open;

    /// <summary>UTC timestamp when the alert was resolved. Null = not yet resolved.</summary>
    public DateTime? ResolvedAt { get; set; }

    /// <summary>Username or admin ID of who resolved the alert. Null = not yet resolved.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(256)]
    public string? ResolvedBy { get; set; }
}

/// <summary>Lifecycle status of an operational alert.</summary>
/// <summary>
/// Represents the AlertStatus type.
/// </summary>
public enum AlertStatus
{
    /// <summary>New alert — not yet reviewed.</summary>
    Open = 1,

    /// <summary>Reviewed and acknowledged — action may still be pending.</summary>
    Acknowledged = 2,

    /// <summary>Fully resolved — no further action needed.</summary>
    Resolved = 3,
}
