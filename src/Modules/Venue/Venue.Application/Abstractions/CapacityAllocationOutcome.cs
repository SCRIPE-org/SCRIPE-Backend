using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Abstractions;

/// <summary>
/// The outcome of <see cref="ICapacityBucketAllocator.TryAllocateAsync"/>. <see cref="Evaluation"/>
/// is always populated (allowed or rejected) so the caller can translate a non-allowed outcome into
/// the right typed <c>Error</c>; <see cref="TouchedBuckets"/> is populated only when
/// <c>Evaluation.IsAllowed</c> is true, naming every <see cref="ResourceCapacityBucket"/> row the
/// D-24 compare-and-swap successfully committed for this allocation.
/// </summary>
public sealed record CapacityAllocationOutcome(
    ConflictEvaluation Evaluation,
    IReadOnlyList<ResourceBucketKey> TouchedBuckets
);
