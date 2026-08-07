using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.BookingRequest;

/// <summary>BookingRequest repository interface.</summary>
public interface IBookingRequestRepository : IRepository<Entity, Guid>
{
    /// <summary>The most recent BookingRequest row for a Reservation (a reservation may only ever have one in this work package, but the lookup stays plural-safe).</summary>
    Task<Entity?> GetByReservationIdAsync(Guid reservationId, CancellationToken ct = default);
}
