using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Gets paginated schedulable resources.</summary>
public sealed record GetSchedulableResourcesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    IReadOnlyList<string>? FacilityResourceProfileIds = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<SchedulableResourceListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
