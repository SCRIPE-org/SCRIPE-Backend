using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using FacilityOperations.Application.DTOs;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Get facilities with pagination
/// </summary>
public sealed record GetFacilitiesQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IQuery<Result<PagedResult<FacilityListResponse>>>;

/// <summary>
/// Get facility by ID — cached for 10 minutes
/// </summary>
public sealed record GetFacilityByIdQuery(string Id) : IQuery<Result<FacilityResponse>>, ICacheable
{
    public string CacheKey => $"Facilities:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
