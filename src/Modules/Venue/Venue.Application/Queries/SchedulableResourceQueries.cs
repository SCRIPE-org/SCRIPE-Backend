using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get schedulableResources with pagination
/// </summary>
public sealed record GetSchedulableResourcesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    IReadOnlyList<string>? FacilityResourceProfileIds = null
) : IQuery<Result<PagedResult<SchedulableResourceListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>
/// Get schedulableResource by ID — cached for 10 minutes
/// </summary>
public sealed record GetSchedulableResourceByIdQuery(string Id)
    : IQuery<Result<SchedulableResourceResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"SchedulableResources:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>
/// Evaluate every Slice A publication prerequisite for a schedulable resource — never
/// fail-fast, always returns the complete checklist so a caller can show every unmet
/// precondition at once. Not cached: readiness can change from other modules' writes
/// (e.g. the FacilityOperations profile becoming inactive) between polls.
/// </summary>
public sealed record GetSchedulableResourcePublicationChecklistQuery(string Id)
    : IQuery<Result<PublicationChecklistReport>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
