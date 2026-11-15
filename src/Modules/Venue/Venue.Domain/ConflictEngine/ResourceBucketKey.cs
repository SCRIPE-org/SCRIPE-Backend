namespace Venue.Domain.ConflictEngine;

/// <summary>
/// The natural key of a <c>ResourceCapacityBucket</c> row (Decision Register D-24):
/// <c>(ResourceId, BucketStartUtc)</c> — tenant scoping is the caller's responsibility, since
/// this pure engine is never handed a tenant id. Comparable so callers can derive the
/// deterministic multi-resource lock order the compare-and-swap protocol requires: ascending by
/// <see cref="ResourceId"/>, then by <see cref="BucketStartUtc"/>.
/// </summary>
/// <param name="ResourceId">Identifier of the schedulable resource.</param>
/// <param name="BucketStartUtc">UTC start timestamp of the 30-minute capacity bucket.</param>
public readonly record struct ResourceBucketKey(Guid ResourceId, DateTime BucketStartUtc)
    : IComparable<ResourceBucketKey>
{
    /// <summary>
    /// Compares this bucket key to <paramref name="other"/> by <see cref="ResourceId"/> then
    /// <see cref="BucketStartUtc"/> to establish a deterministic lock order.
    /// </summary>
    /// <param name="other">The other bucket key to compare against.</param>
    /// <returns>A signed integer indicating the relative order of the two keys.</returns>
    public int CompareTo(ResourceBucketKey other)
    {
        var byResource = ResourceId.CompareTo(other.ResourceId);
        return byResource != 0 ? byResource : BucketStartUtc.CompareTo(other.BucketStartUtc);
    }
}
