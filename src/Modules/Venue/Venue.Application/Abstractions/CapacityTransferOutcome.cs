using Venue.Domain.ConflictEngine;

namespace Venue.Application.Abstractions;

/// <summary>
/// Result of securing the target and releasing the source bucket deltas inside an open
/// RSB transaction. The caller must still perform the guarded Reservation mutation before commit.
/// </summary>
public sealed record CapacityTransferOutcome(
    ConflictEvaluation Evaluation,
    IReadOnlyList<ResourceBucketKey> SourceBuckets,
    IReadOnlyList<ResourceBucketKey> TargetBuckets
);
