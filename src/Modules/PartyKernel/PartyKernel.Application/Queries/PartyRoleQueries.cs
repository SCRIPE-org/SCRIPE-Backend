using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get partyRoles with pagination
/// </summary>
public sealed record GetPartyRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? PartyId = null
) : IQuery<Result<PagedResult<PartyRoleListResponse>>>;

/// <summary>
/// Get partyRole by ID — cached for 10 minutes
/// </summary>
public sealed record GetPartyRoleByIdQuery(Guid Id) : IQuery<Result<PartyRoleResponse>>, ICacheable
{
    public string CacheKey => $"PartyRoles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
