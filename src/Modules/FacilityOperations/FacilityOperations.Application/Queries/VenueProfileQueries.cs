using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using FacilityOperations.Application.DTOs;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Get venueProfiles with pagination
/// </summary>
public sealed record GetVenueProfilesQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IQuery<Result<PagedResult<VenueProfileListResponse>>>;

/// <summary>
/// Get venueProfile by ID — cached for 10 minutes
/// </summary>
public sealed record GetVenueProfileByIdQuery(string Id) : IQuery<Result<VenueProfileResponse>>, ICacheable
{
    public string CacheKey => $"VenueProfiles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
