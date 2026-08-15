using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get contactPoints with pagination
/// </summary>
public sealed record GetContactPointsQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IQuery<Result<PagedResult<ContactPointListResponse>>>;

/// <summary>
/// Get contactPoint by ID — cached for 10 minutes
/// </summary>
public sealed record GetContactPointByIdQuery(string Id) : IQuery<Result<ContactPointResponse>>, ICacheable
{
    public string CacheKey => $"ContactPoints:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
