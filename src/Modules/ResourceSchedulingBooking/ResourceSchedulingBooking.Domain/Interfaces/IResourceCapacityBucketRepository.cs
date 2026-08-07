using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.ResourceCapacityBucket;

/// <summary>
/// ResourceCapacityBucket repository interface — the D-24 compare-and-swap record accessor.
/// Deliberately narrower than the generic <see cref="IRepository{TEntity,TId}"/> read/write
/// surface for the two operations the CAS protocol actually needs: an initial read (creating the
/// row on first use) and a version-guarded conditional update that reports rows-affected rather
/// than throwing.
/// </summary>
public interface IResourceCapacityBucketRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// Returns the bucket row for <c>(TenantId, ResourceId, BucketStartUtc)</c>, creating it with
    /// <c>ConsumedQuantity=0, Version=0</c> if this is the first allocation ever attempted against
    /// it ("a bucket is created on first use" — D-24). The returned instance is detached/untracked
    /// so callers always drive further mutation through <see cref="TryApplyDeltaAsync"/>, never
    /// through the change tracker.
    /// </summary>
    Task<Entity> GetOrCreateAsync(Guid tenantId, Guid resourceId, DateTime bucketStartUtc, CancellationToken ct = default);

    /// <summary>
    /// Applies the D-24 compare-and-swap:
    /// <c>UPDATE ... SET ConsumedQuantity=@newConsumedQuantity, Version=Version+1
    /// WHERE TenantId=@tenantId AND ResourceId=@resourceId AND BucketStartUtc=@bucketStartUtc
    /// AND Version=@observedVersion</c>. Executes immediately against the database (bypassing the
    /// change tracker) so the caller observes the true row count. Returns the number of rows
    /// affected — 0 means the read used to compute <paramref name="newConsumedQuantity"/> was
    /// stale and the caller must re-read and retry.
    /// </summary>
    Task<int> TryApplyDeltaAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        int newConsumedQuantity,
        int observedVersion,
        CancellationToken ct = default);
}
