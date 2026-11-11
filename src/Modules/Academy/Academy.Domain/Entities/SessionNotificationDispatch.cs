using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Durable dispatch record guaranteeing idempotent delivery of session lifecycle notifications.
/// Prevents duplicates across retries, restarts, and multiple backend nodes.
/// </summary>
public sealed class SessionNotificationDispatch : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid SessionId { get; set; }
    public string NotificationType { get; set; } = string.Empty; // "Reminder15Min", "Completed"
    public Guid TargetUserId { get; set; }
    public DateTime ScheduleStartUtc { get; set; }
    public DateTime DispatchedAtUtc { get; set; }
    public string RecipientRole { get; set; } = string.Empty; // "Coach", "Operations"
    public string Locale { get; set; } = "en";
}
