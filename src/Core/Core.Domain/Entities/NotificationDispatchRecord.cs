using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;

namespace Core.Domain.Entities;

/// <summary>
/// Durable idempotency and delivery-state record for notification dispatches stored alongside notifications in Identity persistence.
/// Ensures duplicate suppression across retries while allowing failed deliveries to be retried safely.
/// </summary>
public class NotificationDispatchRecord
{
    /// <summary>Gets or sets the primary identifier.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Gets or sets the nullable tenant identifier for domain filtering and diagnostics.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Gets or sets the non-null scope tenant identifier (<see cref="Guid.Empty"/> when <see cref="TenantId"/> is <see langword="null"/>)
    /// used in the cross-provider unique composite index.
    /// </summary>
    public Guid ScopeTenantId { get; set; }

    /// <summary>Gets or sets the caller-supplied idempotency key for this dispatch.</summary>
    [Required]
    [MaxLength(200)]
    public string DispatchKey { get; set; } = null!;

    /// <summary>Gets or sets the resolved recipient user/admin identifier.</summary>
    public Guid TargetUserId { get; set; }

    /// <summary>Gets or sets the logical target mode of the originating notification request.</summary>
    public NotificationTarget TargetType { get; set; }

    /// <summary>Gets or sets the notification category.</summary>
    public NotificationCategory Category { get; set; }

    /// <summary>Gets or sets the current dispatch lifecycle status.</summary>
    public NotificationDispatchStatus Status { get; set; } = NotificationDispatchStatus.Pending;

    /// <summary>Gets or sets whether an in-app notification row has already been persisted for this recipient.</summary>
    public bool InAppDispatched { get; set; }

    /// <summary>Gets or sets whether email delivery succeeded for this recipient (or was intentionally skipped).</summary>
    public bool EmailDispatched { get; set; }

    /// <summary>Gets or sets the optional persisted <see cref="UserNotification"/> identifier when in-app delivery ran.</summary>
    public Guid? UserNotificationId { get; set; }

    /// <summary>Gets or sets the number of delivery attempts performed for this dispatch key and recipient.</summary>
    public int AttemptCount { get; set; } = 1;

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets the UTC timestamp of the most recent delivery attempt.</summary>
    public DateTime LastAttemptAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets the UTC timestamp when dispatch completed successfully.</summary>
    public DateTime? DispatchedAtUtc { get; set; }

    /// <summary>Gets or sets the truncated failure diagnostic when the latest attempt failed.</summary>
    [MaxLength(500)]
    public string? LastError { get; set; }
}
