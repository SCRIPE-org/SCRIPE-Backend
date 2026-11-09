using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get facilityResourceProfiles with pagination
/// </summary>
public sealed record GetFacilityResourceProfilesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? FacilityId = null
) : IQuery<Result<PagedResult<FacilityResourceProfileListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>
/// Get facilityResourceProfile by ID — cached for 10 minutes
/// </summary>
public sealed record GetFacilityResourceProfileByIdQuery(string Id)
    : IQuery<Result<FacilityResourceProfileResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"FacilityResourceProfiles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
    public string RequiredFeatureName => "Venue.Enabled";
}
