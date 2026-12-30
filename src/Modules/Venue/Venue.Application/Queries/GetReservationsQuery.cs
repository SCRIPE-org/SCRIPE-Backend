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
    string? CustomerContactId = null
) : IQuery<Result<PagedResult<ReservationListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
