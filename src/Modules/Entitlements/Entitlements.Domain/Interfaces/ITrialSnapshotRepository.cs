using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for trial snapshots — captures resource state at trial start.
/// </summary>
public interface ITrialSnapshotRepository
{
    /// <summary>Add a new trial snapshot.</summary>
    Task<TrialSnapshot> AddAsync(TrialSnapshot snapshot, CancellationToken ct = default);

    /// <summary>Get the snapshot for a specific subscription.</summary>
    Task<TrialSnapshot?> GetBySubscriptionIdAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );
}
