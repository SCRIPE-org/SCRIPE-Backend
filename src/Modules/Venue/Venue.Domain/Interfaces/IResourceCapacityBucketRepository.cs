using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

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
    /// Reads an existing bucket through the ambient tenant filter. Unlike
    /// <see cref="GetOrCreateAsync"/>, terminal capacity release must fail closed when the ledger
    /// names a bucket that no longer exists; silently creating a zero bucket would hide corruption
    /// and make the subsequent negative delta invalid.
    /// </summary>
    Task<Entity?> GetExistingAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the bucket row for <c>(TenantId, ResourceId, BucketStartUtc)</c>, creating it with
    /// <c>ConsumedQuantity=0, Version=0</c> if this is the first allocation ever attempted against
    /// it ("a bucket is created on first use" — D-24). The returned instance is detached/untracked
    /// so callers always drive further mutation through <see cref="TryApplyDeltaAsync"/>, never
    /// through the change tracker.
    /// </summary>
    Task<Entity> GetOrCreateAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        CancellationToken ct = default
    );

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
        CancellationToken ct = default
    );

    /// <summary>
    /// Background-job counterpart of <see cref="GetOrCreateAsync"/> — reads the bucket row for
    /// <c>(TenantId, ResourceId, BucketStartUtc)</c> bypassing the ambient tenant filter (R-04: a
    /// background job has no ambient tenant, so the ordinary ambient-filtered accessors would
    /// silently see nothing). Deliberately does NOT create the row if missing: a missing bucket
    /// during hold-expiry release means the bucket a hold's own <see cref="CapacityLedgerEntry"/>
    /// says it touched no longer exists, which is a data-integrity anomaly the caller must treat as
    /// an error, never as "nothing to release".
    /// </summary>
    Task<Entity?> GetExistingIgnoreFiltersAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Background-job counterpart of <see cref="TryApplyDeltaAsync"/> — the same D-24
    /// compare-and-swap, bypassing the ambient tenant filter (R-04) so the hold-expiry job can
    /// apply a release delta for the correct tenant instead of silently matching zero rows.
    /// Returns the number of rows affected — 0 means the observed version was stale (concurrent
    /// activity on this bucket) and, per D-24, the caller must NOT retry: it takes no action on
    /// this hold and lets the next job run re-attempt from a fresh read.
    /// </summary>
    Task<int> TryApplyDeltaIgnoreFiltersAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        int newConsumedQuantity,
        int observedVersion,
        CancellationToken ct = default
    );
}
