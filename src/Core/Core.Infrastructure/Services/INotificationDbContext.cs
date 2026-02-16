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

    /// <summary>
    /// Resolve user IDs that have the specified role.
    /// </summary>
    Task<List<Guid>> GetUserIdsByRoleAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Resolve user IDs that belong to the specified tenant.
    /// </summary>
    Task<List<Guid>> GetUserIdsByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Resolve all user IDs for broadcast notifications.
    /// </summary>
    Task<List<Guid>> GetAllUserIdsAsync(CancellationToken ct = default);
}
