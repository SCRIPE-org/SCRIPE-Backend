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
string? Search = null
) : IQuery<Result<PagedResult<FacilityResourceProfileListResponse>>>;

/// <summary>
/// Get facilityResourceProfile by ID — cached for 10 minutes
/// </summary>
public sealed record GetFacilityResourceProfileByIdQuery(string Id) : IQuery<Result<FacilityResourceProfileResponse>>, ICacheable
{
    public string CacheKey => $"FacilityResourceProfiles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
