using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.BookingRequest;

/// <summary>BookingRequest repository interface.</summary>
/// <summary>
/// Represents the IBookingRequestRepository type.
/// </summary>
public interface IBookingRequestRepository : IRepository<Entity, Guid>
{
    /// <summary>The most recent BookingRequest row for a Reservation (a reservation may only ever have one in this work package, but the lookup stays plural-safe).</summary>
    Task<Entity?> GetByReservationIdAsync(Guid reservationId, CancellationToken ct = default);

    /// <summary>Paged bookingRequests, optionally scoped to one reservation (the natural filter — a BookingRequest belongs to exactly one Reservation and has no ResourceId of its own).</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    );
}
