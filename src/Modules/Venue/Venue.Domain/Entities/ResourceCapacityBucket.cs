using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// The compare-and-swap record for allocation concurrency (Decision Register D-24) — the mutable,
/// versioned row `CreateHoldCommand`'s retry loop writes through. One row per
/// <c>(TenantId, ResourceId, BucketStartUtc)</c>, created on first use, at a fixed 30-minute
/// bucket granularity.
///
/// <see cref="ConsumedQuantity"/>/<see cref="Version"/> exist for locking, index selectivity, and
/// capacity reporting ONLY — booking overlap correctness is always evaluated on exact half-open
/// intervals via <c>ConflictEvaluator</c> against real allocation rows (D-18), never by comparing
/// bucket contents. A successful capacity mutation performs
/// <c>UPDATE ... SET ConsumedQuantity=@new, Version=Version+1 WHERE ... AND Version=@observed</c>;
/// zero rows affected means the read was stale and the caller must retry (bounded at 3 attempts,
/// jittered backoff, then `conflict.row-version`).
/// </summary>
public class ResourceCapacityBucket : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the resource this bucket tracks (ordinary FK, no navigation back).</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Bucket floor, UTC — always aligned to the 30-minute grid (D-24).</summary>
    public DateTime BucketStartUtc { get; set; }

    /// <summary>Current committed + held quantity in this bucket, across all active allocations overlapping it.</summary>
    public int ConsumedQuantity { get; set; }

    /// <summary>Optimistic concurrency token — the CAS target. Incremented on every successful write.</summary>
    public int Version { get; set; }

    /// <summary>UTC timestamp when this bucket was last updated.</summary>
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
