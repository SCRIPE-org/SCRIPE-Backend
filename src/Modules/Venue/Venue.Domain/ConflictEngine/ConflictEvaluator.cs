using Venue.Domain.Entities;

namespace Venue.Domain.ConflictEngine;

/// <summary>
/// The pure conflict-evaluation core for resource scheduling and booking allocations.
/// Decides whether an <see cref="AllocationRequest"/> is legal given already-observed
/// state. This class never touches a database, never takes a lock, and never retries — it makes
/// the yes/no decision and explains it; persistence supplies the observed inputs and enforces
/// atomicity around them. Fully unit-testable without a database.
///
/// Slice B scope (Decision Register, 2026-08-07 changelog entry): only
/// <see cref="ResourceAllocationMode.SingleUnit"/> (Exclusive) and
/// <see cref="ResourceAllocationMode.PooledUnits"/> (SharedCapacity) are implemented. The other
/// five capacity models named in Architecture Map §6.1 (Partitioned, NamedUnits, GroupCapacity,
/// Composite, AlternativePool) have no backing entities yet and are out of scope.
/// </summary>
public static class ConflictEvaluator
{
    /// <summary>
    /// The bucket granularity <see cref="DecomposeBuckets"/> and <see cref="DeriveLockOrder"/>
    /// use when the caller does not specify one. A recorded, changeable parameter (D-24) — not
    /// an assumption buried in the comparison logic.
    /// </summary>
    public static readonly TimeSpan DefaultBucketSize = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Decides whether <paramref name="request"/> may be allocated against
    /// <paramref name="graph"/>'s resource, given the already-resolved <paramref name="availability"/>
    /// and the already-observed <paramref name="active"/> commitments. Never throws for a
    /// legitimate domain outcome — every reachable rejection is a structured
    /// <see cref="ConflictEvaluation"/>. Throws only for caller wiring bugs (mismatched resource
    /// ids across the inputs), the same way <see cref="TimeInterval"/>'s own constructor throws
    /// for a structurally invalid interval rather than returning one.
    /// </summary>
    public static ConflictEvaluation Evaluate(
        ResourceGraph graph,
        IReadOnlyList<CapacityPolicy> policies,
        AvailabilityProjection availability,
        IReadOnlyList<ActiveAllocation> active,
        AllocationRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(policies);
        ArgumentNullException.ThrowIfNull(availability);
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(request);

        if (graph.ResourceId != request.ResourceId)
            throw new ArgumentException(
                "ResourceGraph.ResourceId must match AllocationRequest.ResourceId.",
                nameof(graph)
            );
        if (availability.ResourceId != request.ResourceId)
            throw new ArgumentException(
                "AvailabilityProjection.ResourceId must match AllocationRequest.ResourceId.",
                nameof(availability)
            );

        var effectiveInterval = request.EffectiveInterval;

        // Availability is checked before capacity: there is no point naming a capacity
        // shortfall for a slot the resource is not even open during (and it keeps the reported
        // reason code singular and specific rather than picking arbitrarily between two true
        // failures).
        if (!IsFullyOpen(effectiveInterval, availability.OpenIntervals))
        {
            return ConflictEvaluation.Rejected(
                request.ResourceId,
                effectiveInterval,
                ConflictReasonCode.AvailabilityNotOpen,
                $"Resource {request.ResourceId} has no open availability window covering {effectiveInterval}."
            );
        }

        // Slice B is leaf-only, and CapacityPolicy (as shipped) carries no ResourceId of its
        // own — it is an EF owned type on exactly one SchedulableResource, not a keyed
        // collection. The list shape anticipates a future multi-resource (composite) evaluation;
        // for now the caller is expected to pass the single policy governing graph.ResourceId.
        var policy = policies.Count > 0 ? policies[0] : null;
        if (policy is null)
        {
            return ConflictEvaluation.Rejected(
                request.ResourceId,
                effectiveInterval,
                ConflictReasonCode.CapacityPolicyMissing,
                $"No capacity policy was supplied for resource {request.ResourceId}."
            );
        }

        // Active allocations are already-normalized commitments — buffers were baked in when
        // each was originally written (D-10) — so only the incoming request is expanded here.
        // Overlap is always exact-interval (TimeInterval.Overlaps), never bucket equality (D-18).
        var overlapping = active
            .Where(a =>
                a.ResourceId == request.ResourceId && a.Interval.Overlaps(effectiveInterval)
            )
            .ToList();

        return policy.AllocationMode switch
        {
            ResourceAllocationMode.SingleUnit => EvaluateExclusive(
                request,
                effectiveInterval,
                overlapping
            ),
            ResourceAllocationMode.PooledUnits => EvaluateSharedCapacity(
                request,
                effectiveInterval,
                overlapping,
                policy
            ),
            _ => throw new NotSupportedException(
                $"ConflictEvaluator.Evaluate does not implement AllocationMode '{policy.AllocationMode}' "
                    + "— Slice B ships SingleUnit/PooledUnits only (Decision Register, 2026-08-07 changelog entry)."
            ),
        };
    }

    /// <summary>Exclusive rule (Architecture Map §6.1): any overlapping active allocation
    /// rejects, regardless of quantity. <see cref="CapacityPolicy.MaxConcurrentUsage"/> is not
    /// consulted for the decision — Exclusive is categorically "any overlap loses", not
    /// "shared capacity with a limit of one".</summary>
    private static ConflictEvaluation EvaluateExclusive(
        AllocationRequest request,
        TimeInterval effectiveInterval,
        IReadOnlyList<ActiveAllocation> overlapping
    )
    {
        if (overlapping.Count > 0)
        {
            return ConflictEvaluation.Rejected(
                request.ResourceId,
                effectiveInterval,
                ConflictReasonCode.ExclusiveOverlap,
                $"Resource {request.ResourceId} already has {overlapping.Count} overlapping "
                    + "allocation(s) for an exclusive (SingleUnit) resource.",
                effectiveCapacity: 1,
                consumedQuantity: overlapping.Count,
                requestedQuantity: request.Quantity
            );
        }

        return ConflictEvaluation.Allowed(
            request.ResourceId,
            effectiveInterval,
            $"Resource {request.ResourceId} is free for {effectiveInterval}.",
            effectiveCapacity: 1,
            consumedQuantity: 0,
            requestedQuantity: request.Quantity
        );
    }

    /// <summary>SharedCapacity rule (Architecture Map §6.1): <c>sum(active quantities) +
    /// requested &lt;= effective capacity</c>. <see cref="CapacityPolicy.OverbookingAllowed"/>
    /// — stored but unused before this slice — is interpreted as: when true, the capacity
    /// ceiling never rejects (the tenant has explicitly opted into overselling this resource).
    /// This is a genuine interpretive choice in the absence of further specification; see the
    /// work-package report for the rationale.</summary>
    private static ConflictEvaluation EvaluateSharedCapacity(
        AllocationRequest request,
        TimeInterval effectiveInterval,
        IReadOnlyList<ActiveAllocation> overlapping,
        CapacityPolicy policy
    )
    {
        var consumed = overlapping.Sum(a => a.Quantity);
        var projected = consumed + request.Quantity;
        var limit = policy.MaxConcurrentUsage;

        if (projected > limit && !policy.OverbookingAllowed)
        {
            return ConflictEvaluation.Rejected(
                request.ResourceId,
                effectiveInterval,
                ConflictReasonCode.SharedCapacityExceeded,
                $"Shared capacity exceeded: {consumed} already allocated, {request.Quantity} requested, limit {limit}.",
                effectiveCapacity: limit,
                consumedQuantity: consumed,
                requestedQuantity: request.Quantity
            );
        }

        return ConflictEvaluation.Allowed(
            request.ResourceId,
            effectiveInterval,
            $"Shared capacity available: {consumed} already allocated, {request.Quantity} requested, limit {limit}.",
            effectiveCapacity: limit,
            consumedQuantity: consumed,
            requestedQuantity: request.Quantity
        );
    }

    /// <summary>
    /// True when every instant in <paramref name="requested"/> is covered by the union of
    /// <paramref name="openIntervals"/>. Touching open windows merge into one continuous span —
    /// a venue open [09:00,12:00) and [12:00,17:00) is open through 12:00 with no gap — which is
    /// deliberately different from allocation-overlap touching, where [09:00,10:00) and
    /// [10:00,11:00) do NOT conflict. Both are correct half-open-interval behaviour for two
    /// different questions ("is this continuously open" vs. "do these two bookings collide").
    /// </summary>
    private static bool IsFullyOpen(
        TimeInterval requested,
        IReadOnlyList<TimeInterval> openIntervals
    )
    {
        if (openIntervals.Count == 0)
            return false;

        var sorted = openIntervals.OrderBy(i => i.StartUtc).ToList();
        var runStart = sorted[0].StartUtc;
        var runEnd = sorted[0].EndUtc;

        foreach (var window in sorted.Skip(1))
        {
            if (window.StartUtc > runEnd)
            {
                // Gap found: the run so far is final. Check coverage before starting a new run.
                if (runStart <= requested.StartUtc && requested.EndUtc <= runEnd)
                    return true;

                runStart = window.StartUtc;
                runEnd = window.EndUtc;
            }
            else if (window.EndUtc > runEnd)
            {
                runEnd = window.EndUtc;
            }
        }

        return runStart <= requested.StartUtc && requested.EndUtc <= runEnd;
    }

    /// <summary>
    /// Pure time math: which fixed-size buckets a half-open interval touches (Decision Register
    /// D-24), floored to a stable epoch so the same wall-clock boundaries are always produced
    /// (e.g. 30-minute buckets always land on :00/:30). Buckets exist only for lock ordering and
    /// index selectivity — never as a correctness shortcut (D-18). <see cref="Evaluate"/> never
    /// calls this; overlap correctness is always exact-interval.
    /// </summary>
    public static IReadOnlyList<DateTime> DecomposeBuckets(
        TimeInterval interval,
        TimeSpan? bucketSize = null
    )
    {
        var size = bucketSize ?? DefaultBucketSize;
        if (size <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(bucketSize),
                "Bucket size must be positive."
            );

        var bucketTicks = size.Ticks;
        var flooredStartTicks = interval.StartUtc.Ticks - (interval.StartUtc.Ticks % bucketTicks);

        var buckets = new List<DateTime>();
        for (var ticks = flooredStartTicks; ticks < interval.EndUtc.Ticks; ticks += bucketTicks)
            buckets.Add(new DateTime(ticks, DateTimeKind.Utc));

        return buckets;
    }

    /// <summary>
    /// Derives the deterministic multi-resource lock order the compare-and-swap protocol
    /// requires (Decision Register D-24): every affected <c>(ResourceId, BucketStartUtc)</c>
    /// pair, sorted ascending by <c>ResourceId</c> then <c>BucketStartUtc</c>. This function does
    /// not take the lock — it only guarantees that any two callers evaluating the same resources
    /// and interval compute the identical order, which is what lets concurrent composite or
    /// partition requests acquire shared buckets without deadlocking each other.
    /// </summary>
    public static IReadOnlyList<ResourceBucketKey> DeriveLockOrder(
        IEnumerable<Guid> resourceIds,
        TimeInterval interval,
        TimeSpan? bucketSize = null
    )
    {
        ArgumentNullException.ThrowIfNull(resourceIds);

        var buckets = DecomposeBuckets(interval, bucketSize);
        var keys = new List<ResourceBucketKey>();

        foreach (var resourceId in resourceIds)
        foreach (var bucketStart in buckets)
            keys.Add(new ResourceBucketKey(resourceId, bucketStart));

        keys.Sort();
        return keys;
    }
}
