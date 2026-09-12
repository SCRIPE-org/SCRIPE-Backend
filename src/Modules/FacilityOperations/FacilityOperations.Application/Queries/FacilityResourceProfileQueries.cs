using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using FacilityOperations.Application.DTOs;

namespace FacilityOperations.Application.Queries;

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
public sealed record GetFacilityResourceProfileByIdQuery(string Id) : IQuery<Result<FacilityResourceProfileResponse>>, ICacheable, IRequireFeature
{
    public string CacheKey => $"FacilityResourceProfiles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
    public string RequiredFeatureName => "Venue.Enabled";
}
