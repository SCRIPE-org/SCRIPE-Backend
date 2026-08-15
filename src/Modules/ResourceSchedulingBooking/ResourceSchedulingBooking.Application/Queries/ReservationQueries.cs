using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using ResourceSchedulingBooking.Application.DTOs;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>
/// Get reservations with pagination, optionally scoped to one resource (the natural filter — a
/// reservation always books exactly one <c>SchedulableResource</c>).
/// </summary>
public sealed record GetReservationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? ResourceId = null
) : IQuery<Result<PagedResult<ReservationListResponse>>>;

/// <summary>Get reservation by ID — cached for 10 minutes.</summary>
public sealed record GetReservationByIdQuery(string Id) : IQuery<Result<ReservationResponse>>, ICacheable
{
    public string CacheKey => $"Reservations:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
