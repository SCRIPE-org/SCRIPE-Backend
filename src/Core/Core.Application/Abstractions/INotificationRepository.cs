using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Repository for user notifications (CRUD + aggregation).
/// Implemented in Identity.Infrastructure (since Identity owns the user DB).
/// </summary>
public interface INotificationRepository
{
    /// <summary>
    /// Get paginated notifications for a user with optional filters.
    /// </summary>
    Task<(IReadOnlyList<UserNotification> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId,
        int page,
        int pageSize,
        bool? isRead = null,
        NotificationCategory? category = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a single notification by ID.
    /// </summary>
    Task<UserNotification?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get unread notification count for a user.
    /// </summary>
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Mark a single notification as read.
    /// Returns true if the notification was found and updated.
    /// </summary>
    Task<bool> MarkAsReadAsync(Guid notificationId, Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Mark all notifications as read for a user.
    /// Returns the count of notifications updated.
    /// </summary>
    Task<int> MarkAllAsReadAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Add a new notification.
    /// </summary>
    Task AddAsync(UserNotification notification, CancellationToken ct = default);

    /// <summary>
    /// Delete a notification for a user.
    /// Returns true if a matching notification was found and deleted.
    /// </summary>
    Task<bool> DeleteAsync(Guid notificationId, Guid userId, CancellationToken ct = default);
}

/// <summary>
/// Repository for notification preferences.
/// </summary>
public interface INotificationPreferenceRepository
{
    /// <summary>
    /// Get all preferences for a user.
    /// </summary>
    Task<IReadOnlyList<NotificationPreference>> GetByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a single preference by ID.
    /// </summary>
    Task<NotificationPreference?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Add a new preference.
    /// </summary>
    Task AddAsync(NotificationPreference preference, CancellationToken ct = default);

    /// <summary>
    /// Save changes (UoW pattern — caller manages transaction).
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
