using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get reservations with pagination, optionally scoped to one resource (the natural filter — a
/// reservation always books exactly one <c>SchedulableResource</c>).
/// </summary>
public sealed record GetReservationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? ResourceId = null,
    string? CustomerPartyId = null
) : IQuery<Result<PagedResult<ReservationListResponse>>>;

/// <summary>Get reservation by ID — cached for 10 minutes.</summary>
/// <summary>
/// Represents the GetReservationByIdQuery type.
/// </summary>
public sealed record GetReservationByIdQuery(string Id)
    : IQuery<Result<ReservationResponse>>,
        ICacheable
{
    public string CacheKey => $"Reservations:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Bounded same-module projection for the canonical operator detail surface. Kept uncached so a
/// just-confirmed reservation and an expiring hold are always read from authoritative state.
/// </summary>
public sealed record GetReservationOperationalDetailQuery(string Id)
    : IQuery<Result<ReservationOperationalDetailResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
