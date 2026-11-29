using Core.Application.Common;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Abstractions;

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
    /// <summary>Attempts to allocate versioned capacity buckets for the specified request.</summary>
    Task<Result<CapacityAllocationOutcome>> TryAllocateAsync(
        Guid tenantId,
        ResourceGraph graph,
        IReadOnlyList<CapacityPolicy> policies,
        AvailabilityProjection availability,
        AllocationRequest request,
        CancellationToken ct = default
    );
}
