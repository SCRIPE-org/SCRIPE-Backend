using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

/// <summary>
/// A bounded operations-calendar row composed entirely from resource scheduling and booking persistence.
/// </summary>
/// <param name="Reservation">The scheduled reservation record.</param>
/// <param name="HoldExpiresAtUtc">Expiration timestamp if the reservation is backed by an active hold.</param>
public sealed record OperationsCalendarAllocation(
    Reservation Reservation,
    DateTime? HoldExpiresAtUtc
);
