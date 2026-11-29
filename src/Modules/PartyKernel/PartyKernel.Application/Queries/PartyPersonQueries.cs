using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get partyPeople with pagination
/// </summary>
public sealed record GetPartyPeopleQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? PartyId = null
) : IQuery<Result<PagedResult<PartyPersonListResponse>>>;

/// <summary>
/// Get partyPerson by ID — cached for 10 minutes
/// </summary>
public sealed record GetPartyPersonByIdQuery(Guid Id)
    : IQuery<Result<PartyPersonResponse>>,
        ICacheable
{
    public string CacheKey => $"PartyPeople:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
