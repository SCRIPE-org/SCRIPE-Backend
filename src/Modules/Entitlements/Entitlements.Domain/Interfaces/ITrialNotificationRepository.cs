using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for TrialNotification — tracks which trial emails have been sent.
/// </summary>
public interface ITrialNotificationRepository
{
    /// <summary>Checks if a notification was already sent for a subscription at a given stage.</summary>
    Task<bool> ExistsAsync(Guid subscriptionId, string stage, CancellationToken ct = default);

    /// <summary>Records a sent notification.</summary>
    Task AddAsync(TrialNotification notification, CancellationToken ct = default);

    /// <summary>Gets all notifications for a subscription.</summary>
    Task<IReadOnlyList<TrialNotification>> GetBySubscriptionAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );
}
