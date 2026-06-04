using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for DunningNotification — tracks which dunning emails have been sent.
/// </summary>
public interface IDunningNotificationRepository
{
    /// <summary>Checks if a notification was already sent for a subscription at a given stage.</summary>
    Task<bool> ExistsAsync(Guid subscriptionId, string stage, CancellationToken ct = default);

    /// <summary>Records a sent notification.</summary>
    Task AddAsync(DunningNotification notification, CancellationToken ct = default);

    /// <summary>Gets all dunning notifications for a subscription.</summary>
    Task<IReadOnlyList<DunningNotification>> GetBySubscriptionAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );
}
