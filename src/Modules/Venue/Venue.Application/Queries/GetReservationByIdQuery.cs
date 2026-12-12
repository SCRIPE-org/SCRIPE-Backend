using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Get reservation by ID — cached for 10 minutes.</summary>
public sealed record GetReservationByIdQuery(string Id)
    : IQuery<Result<ReservationResponse>>,
        ICacheable,
        IRequireFeature
{
    /// <inheritdoc />
    public string CacheKey => $"Reservations:{Id}";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
