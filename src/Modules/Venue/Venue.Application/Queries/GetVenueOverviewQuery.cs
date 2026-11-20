using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Authoritative aggregated overview query for Venue operational dashboards.
/// Returns complete overview projection (KPIs, load buckets, upcoming bookings, resource states) in a single CQRS query.
/// </summary>
public sealed record GetVenueOverviewQuery(string? FacilityId = null, string? Date = null)
    : IQuery<Result<VenueOverviewDto>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
