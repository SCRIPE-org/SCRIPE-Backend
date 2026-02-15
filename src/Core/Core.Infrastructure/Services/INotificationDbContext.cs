using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Services;

/// <summary>
/// Interface for DbContext that supports notification storage.
/// Implemented by module DbContexts that host notification tables.
/// Mirrors IAuditDbContext pattern.
/// </summary>
public interface INotificationDbContext
{
    DbSet<UserNotification> UserNotifications { get; }
    DbSet<NotificationPreference> NotificationPreferences { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
