using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Notification service for sending in-app notifications.
/// Mirrors IAuditService — any module can inject this to send notifications.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Send a notification to a specific user.
    /// Creates the DB record and pushes via SignalR in real-time.
    /// </summary>
    Task SendAsync(
        string title,
        string body,
        NotificationType type,
        NotificationTarget target,
        Guid? userId = null,
        Guid? tenantId = null,
        NotificationCategory category = NotificationCategory.General,
        string? actionUrl = null,
        string? metadataJson = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get unread count for a user (used by NotificationHub on connect).
    /// </summary>
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default);
}
