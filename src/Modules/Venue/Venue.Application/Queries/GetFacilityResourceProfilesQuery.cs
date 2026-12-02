using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Gets paginated facility resource profiles.</summary>
public sealed record GetFacilityResourceProfilesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? FacilityId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<FacilityResourceProfileListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
