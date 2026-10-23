using Core.Domain.Abstractions;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Tracks which dunning notifications have been sent to prevent duplicates.
/// Each subscription can have one notification per stage per dunning cycle.
///
/// Stages:
///   "PaymentFailed"    — Immediate: payment failed, update method
///   "GraceWarning"     — Mid-grace: account at risk, update soon
///   "GraceFinalWarning" — Near end: last chance before suspension
///   "Expired"          — Grace ended: account downgraded/expired
/// </summary>
public class DunningNotification : AuditableEntity<Guid>
{
    /// <summary>The subscription this notification belongs to.</summary>
    public Guid SubscriptionId { get; set; }

    /// <summary>The tenant that owns the subscription.</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// The notification stage:
    /// "PaymentFailed", "GraceWarning", "GraceFinalWarning", "Expired"
    /// </summary>
    public string Stage { get; set; } = null!;

    /// <summary>When the notification was sent.</summary>
    public DateTime SentAt { get; set; }

    /// <summary>Email address the notification was sent to (for audit).</summary>
    [AuditRedacted]
    public string? SentToEmail { get; set; }
}
