using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.BookingStatusHistory;

/// <summary>BookingStatusHistory repository interface. Append-only — no update/delete surface beyond the inherited generic one.</summary>
public interface IBookingStatusHistoryRepository : IRepository<Entity, Guid>
{
}
