using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;

namespace Core.Domain.Entities;

/// <summary>
/// In-app notification delivered to a specific user.
/// Standalone entity (like AuditLog) — no BaseEntity inheritance.
/// Stored in the Identity database alongside user data.
/// </summary>
public class UserNotification
{
    public Guid Id { get; set; }

    /// <summary>
    /// Target user who receives this notification.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Tenant context (for scoping in multi-tenant dashboards).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Short notification headline.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = null!;

    /// <summary>
    /// Full notification message body.
    /// </summary>
    [Required]
    [MaxLength(2000)]
    public string Body { get; set; } = null!;

    /// <summary>
    /// Optional explicit English headline when bilingual payloads are supplied.
    /// </summary>
    [MaxLength(200)]
    public string? TitleEn { get; set; }

    /// <summary>
    /// Optional explicit Arabic headline when bilingual payloads are supplied.
    /// </summary>
    [MaxLength(200)]
    public string? TitleAr { get; set; }

    /// <summary>
    /// Optional explicit English body when bilingual payloads are supplied.
    /// </summary>
    [MaxLength(2000)]
    public string? BodyEn { get; set; }

    /// <summary>
    /// Optional explicit Arabic body when bilingual payloads are supplied.
    /// </summary>
    [MaxLength(2000)]
    public string? BodyAr { get; set; }

    /// <summary>
    /// Visual severity: Info, Success, Warning, Error.
    /// </summary>
    public NotificationType Type { get; set; } = NotificationType.Info;

    /// <summary>
    /// Grouping category: General, Security, System, Activity.
    /// </summary>
    public NotificationCategory Category { get; set; } = NotificationCategory.General;

    /// <summary>
    /// Whether the user has read this notification.
    /// </summary>
    public bool IsRead { get; set; }

    /// <summary>
    /// When the notification was marked as read (UTC).
    /// </summary>
    public DateTime? ReadAt { get; set; }

    /// <summary>
    /// Optional deep-link URL (e.g., "/admin/users/123").
    /// </summary>
    [MaxLength(500)]
    public string? ActionUrl { get; set; }

    /// <summary>
    /// Additional JSON metadata for frontend rendering.
    /// </summary>
    public string? MetadataJson { get; set; }

    /// <summary>
    /// When the notification was created (UTC).
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
