namespace ResourceSchedulingBooking.Domain.ConflictEngine;

/// <summary>
/// The natural key of a <c>ResourceCapacityBucket</c> row (Decision Register D-24):
/// <c>(ResourceId, BucketStartUtc)</c> — tenant scoping is the caller's responsibility, since
/// this pure engine is never handed a tenant id. Comparable so callers can derive the
/// deterministic multi-resource lock order the compare-and-swap protocol requires: ascending by
/// <see cref="ResourceId"/>, then by <see cref="BucketStartUtc"/>.
/// </summary>
public readonly record struct ResourceBucketKey(Guid ResourceId, DateTime BucketStartUtc)
    : IComparable<ResourceBucketKey>
{
    public int CompareTo(ResourceBucketKey other)
    {
        var byResource = ResourceId.CompareTo(other.ResourceId);
        return byResource != 0 ? byResource : BucketStartUtc.CompareTo(other.BucketStartUtc);
    }
}
