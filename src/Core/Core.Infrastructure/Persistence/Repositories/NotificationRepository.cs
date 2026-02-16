using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.Specifications;
using Core.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence.Repositories;

/// <summary>
/// Notification repository backed by any DbContext implementing INotificationDbContext.
/// Can be registered by any module (Identity, Orders, etc.).
/// </summary>
public sealed class NotificationRepository : INotificationRepository
{
    private readonly INotificationDbContext _db;

    public NotificationRepository(INotificationDbContext db) => _db = db;

    /// <inheritdoc />
    public async Task<(IReadOnlyList<UserNotification> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId,
        int page,
        int pageSize,
        bool? isRead = null,
        NotificationCategory? category = null,
        CancellationToken ct = default
    )
    {
        var query = _db.UserNotifications.Where(new NotificationByUserSpec(userId));

        if (isRead.HasValue)
            query = query.Where(n => n.IsRead == isRead.Value);

        if (category.HasValue)
            query = query.Where(n => n.Category == category.Value);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <inheritdoc />
    public async Task<UserNotification?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.UserNotifications.FindAsync([id], ct);
    }

    /// <inheritdoc />
    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default)
    {
        return await _db.UserNotifications.CountAsync(
            new UnreadNotificationSpec(userId).ToExpression(),
            ct
        );
    }

    /// <inheritdoc />
    public async Task<bool> MarkAsReadAsync(
        Guid notificationId,
        Guid userId,
        CancellationToken ct = default
    )
    {
        var notification = await _db.UserNotifications.FirstOrDefaultAsync(
            n => n.Id == notificationId && n.UserId == userId && !n.IsRead,
            ct
        );

        if (notification is null)
            return false;

        notification.IsRead = true;
        notification.ReadAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<int> MarkAllAsReadAsync(Guid userId, CancellationToken ct = default)
    {
        var unread = await _db
            .UserNotifications.Where(new UnreadNotificationSpec(userId))
            .ToListAsync(ct);

        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return unread.Count;
    }

    /// <inheritdoc />
    public async Task AddAsync(UserNotification notification, CancellationToken ct = default)
    {
        _db.UserNotifications.Add(notification);
        await _db.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid notificationId, CancellationToken ct = default)
    {
        var notification = await _db.UserNotifications.FindAsync([notificationId], ct);
        if (notification is not null)
        {
            _db.UserNotifications.Remove(notification);
            await _db.SaveChangesAsync(ct);
        }
    }
}

/// <summary>
/// Notification preference repository backed by any DbContext implementing INotificationDbContext.
/// Can be registered by any module (Identity, Orders, etc.).
/// </summary>
public sealed class NotificationPreferenceRepository : INotificationPreferenceRepository
{
    private readonly INotificationDbContext _db;

    public NotificationPreferenceRepository(INotificationDbContext db) => _db = db;

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationPreference>> GetByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await _db
            .NotificationPreferences.Where(new NotificationPreferenceByUserSpec(userId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<NotificationPreference?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.NotificationPreferences.FindAsync([id], ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(NotificationPreference preference, CancellationToken ct = default)
    {
        _db.NotificationPreferences.Add(preference);
        // SaveChanges called by the handler after all upserts
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        await _db.SaveChangesAsync(ct);
    }
}
