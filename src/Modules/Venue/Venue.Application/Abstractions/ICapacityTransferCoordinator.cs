using Core.Application.Common;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Abstractions;

/// <summary>Result of securing the target and releasing the source bucket deltas inside an open
/// RSB transaction. The caller must still perform the guarded Reservation mutation before commit.</summary>
/// <summary>
/// Represents the CapacityTransferOutcome type.
/// </summary>
public sealed record CapacityTransferOutcome(
    ConflictEvaluation Evaluation,
    IReadOnlyList<ResourceBucketKey> SourceBuckets,
    IReadOnlyList<ResourceBucketKey> TargetBuckets
);

/// <summary>Coordinates the D-24 bucket protocol for T14/T15. It deliberately does not mutate the
/// reservation: the caller's guarded expected-allocation SQL update is the booking-operation
/// linearization point.</summary>
/// <summary>
/// Represents the ICapacityTransferCoordinator type.
/// </summary>
public interface ICapacityTransferCoordinator
{
    Task<Result<CapacityTransferOutcome>> TryTransferAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource targetResource,
        TimeInterval targetInterval,
        AvailabilityProjection targetAvailability,
        CancellationToken ct = default
    );
}
