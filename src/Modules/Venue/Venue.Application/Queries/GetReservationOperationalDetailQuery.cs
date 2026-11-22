using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Bounded same-module projection for the canonical operator detail surface. Kept uncached so a
/// just-confirmed reservation and an expiring hold are always read from authoritative state.
/// </summary>
public sealed record GetReservationOperationalDetailQuery(string Id)
    : IQuery<Result<ReservationOperationalDetailResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
