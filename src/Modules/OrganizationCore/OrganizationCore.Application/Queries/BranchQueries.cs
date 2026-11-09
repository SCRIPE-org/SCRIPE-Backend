using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Get branches with pagination
/// </summary>
public sealed record GetBranchesQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : IQuery<Result<PagedResult<BranchListResponse>>>;

/// <summary>
/// Get branch by ID — cached for 10 minutes
/// </summary>
public sealed record GetBranchByIdQuery(string Id) : IQuery<Result<BranchResponse>>, ICacheable
{
    public string CacheKey => $"Branches:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
