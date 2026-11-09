using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get bookingHolds with pagination, optionally scoped to one reservation (the natural filter — a
/// BookingHold references its owning Reservation by id and has no ResourceId of its own).
/// </summary>
public sealed record GetBookingHoldsQuery(
    int Page = 1,
    int PageSize = 20,
    string? ReservationId = null
) : IQuery<Result<PagedResult<BookingHoldListResponse>>>;

/// <summary>Get bookingHold by ID — cached for 10 minutes.</summary>
/// <summary>
/// Represents the GetBookingHoldByIdQuery type.
/// </summary>
public sealed record GetBookingHoldByIdQuery(string Id)
    : IQuery<Result<BookingHoldResponse>>,
        ICacheable
{
    public string CacheKey => $"BookingHolds:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
