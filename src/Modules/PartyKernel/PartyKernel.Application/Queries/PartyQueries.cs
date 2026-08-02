using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get parties with pagination
/// </summary>
public sealed record GetPartiesQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IQuery<Result<PagedResult<PartyListResponse>>>;

/// <summary>
/// Get party by ID — cached for 10 minutes
/// </summary>
public sealed record GetPartyByIdQuery(string Id) : IQuery<Result<PartyResponse>>, ICacheable
{
    public string CacheKey => $"Parties:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
