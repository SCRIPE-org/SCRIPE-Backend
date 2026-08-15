using Core.Application.Common;
using ResourceSchedulingBooking.Domain.ConflictEngine;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.Abstractions;

/// <summary>
/// The outcome of <see cref="ICapacityBucketAllocator.TryAllocateAsync"/>. <see cref="Evaluation"/>
/// is always populated (allowed or rejected) so the caller can translate a non-allowed outcome into
/// the right typed <c>Error</c>; <see cref="TouchedBuckets"/> is populated only when
/// <c>Evaluation.IsAllowed</c> is true, naming every <see cref="ResourceCapacityBucket"/> row the
/// D-24 compare-and-swap successfully committed for this allocation.
/// </summary>
public sealed record CapacityAllocationOutcome(
    ConflictEvaluation Evaluation,
    IReadOnlyList<ResourceBucketKey> TouchedBuckets);

/// <summary>
/// Owns the D-24 compare-and-swap retry loop around the pure
/// <c>Domain.ConflictEngine.ConflictEvaluator.Evaluate</c> decision: re-reads active allocations
/// and re-evaluates fresh on every attempt, applies the versioned bucket update for an allowed
/// request, and retries up to 3 times with jittered backoff when a bucket's observed version has
/// gone stale. Returns <see cref="Result{TValue}.IsFailure"/> only for the retryable-exhausted
/// (`conflict.row-version`) infrastructure outcome — a genuine business rejection (availability
/// closed, exclusive overlap, shared capacity exceeded) is reported as a <em>successful</em> call
/// whose <see cref="CapacityAllocationOutcome.Evaluation"/> says <c>IsAllowed = false</c>, since
/// that is a deterministic decision, not a fault.
/// </summary>
public interface ICapacityBucketAllocator
{
    Task<Result<CapacityAllocationOutcome>> TryAllocateAsync(
        Guid tenantId,
        ResourceGraph graph,
        IReadOnlyList<CapacityPolicy> policies,
        AvailabilityProjection availability,
        AllocationRequest request,
        CancellationToken ct = default);
}
