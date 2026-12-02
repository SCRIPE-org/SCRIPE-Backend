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
    DbSet<NotificationDispatchRecord> NotificationDispatchRecords { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve recipient IDs assigned to a role and within the explicit tenant scope. A null
    /// tenant ID represents platform-level recipients only.
    /// </summary>
    Task<List<Guid>> GetUserIdsByRoleAsync(
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Determine whether an active notification recipient is in the requested tenant scope. A
    /// null tenant means platform-level recipients, not an unrestricted cross-tenant lookup.
    /// </summary>
    Task<bool> IsRecipientInTenantScopeAsync(
        Guid recipientId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolve user IDs that belong to the specified tenant.
    /// </summary>
    Task<List<Guid>> GetUserIdsByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Resolve all user IDs for broadcast notifications.
    /// </summary>
    Task<List<Guid>> GetAllUserIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// Resolve recipient email address for outbound email notification routing.
    /// </summary>
    Task<string?> GetRecipientEmailAsync(Guid recipientId, CancellationToken ct = default) =>
        Task.FromResult<string?>(null);
}
