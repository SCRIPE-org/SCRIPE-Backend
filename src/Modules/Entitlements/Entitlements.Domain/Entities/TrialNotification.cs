using Core.Domain.Abstractions;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Tracks which trial notifications have been sent to prevent duplicates.
/// Each subscription can have one notification per stage.
/// </summary>
public class TrialNotification : AuditableEntity<Guid>
{
    /// <summary>The subscription this notification belongs to.</summary>
    public Guid SubscriptionId { get; set; }

    /// <summary>The tenant that owns the subscription.</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// The notification stage:
    /// "Welcome", "Midpoint", "3DaysLeft", "LastDay", "Expired", "GraceWarning", "ReEngagement"
    /// </summary>
    public string Stage { get; set; } = null!;

    /// <summary>When the notification was sent.</summary>
    public DateTime SentAt { get; set; }

    /// <summary>Email address the notification was sent to (for audit).</summary>
    [AuditRedacted]
    public string? SentToEmail { get; set; }
}
