using Core.Application.Common;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Abstractions;

/// <summary>
/// Coordinates the D-24 bucket protocol for T14/T15. It deliberately does not mutate the
/// reservation: the caller's guarded expected-allocation SQL update is the booking-operation
/// linearization point.
/// </summary>
public interface ICapacityTransferCoordinator
{
    /// <summary>Attempts to acquire target capacity and stage source release for a reservation transfer.</summary>
    Task<Result<CapacityTransferOutcome>> TryTransferAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource targetResource,
        TimeInterval targetInterval,
        AvailabilityProjection targetAvailability,
        CancellationToken ct = default
    );
}
