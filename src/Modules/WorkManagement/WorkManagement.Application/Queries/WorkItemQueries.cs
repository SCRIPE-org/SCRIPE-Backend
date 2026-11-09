using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using WorkManagement.Application.DTOs;

namespace WorkManagement.Application.Queries;

/// <summary>
/// Get work items with pagination, optional search and optional filtering by
/// the owning entity-type key.
/// </summary>
public sealed record GetWorkItemsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? OwnerEntityTypeKey = null
) : IQuery<Result<PagedResult<WorkItemListResponse>>>;

/// <summary>
/// Get work item by ID — cached for 10 minutes
/// </summary>
public sealed record GetWorkItemByIdQuery(string Id) : IQuery<Result<WorkItemResponse>>, ICacheable
{
    public string CacheKey => $"WorkItems:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
