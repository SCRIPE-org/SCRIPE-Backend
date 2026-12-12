using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get bookingRequests with pagination, optionally scoped to one reservation (the natural filter
/// — a BookingRequest is a narrow satellite of exactly one <c>Reservation</c>; it has no
/// ResourceId of its own).
/// </summary>
public sealed record GetBookingRequestsQuery(
    int Page = 1,
    int PageSize = 20,
    string? ReservationId = null
) : IQuery<Result<PagedResult<BookingRequestListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
