using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
    string? OwnerEntityTypeKey = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<WorkItemListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "WorkManagement.Enabled";
}

/// <summary>
/// Get work item by ID (uncached so per-request <c>PermissionScopes</c> narrowing
/// takes effect immediately without stale cache bypass or negative-cache lockouts).
/// </summary>
public sealed record GetWorkItemByIdQuery(string Id)
    : IQuery<Result<WorkItemResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "WorkManagement.Enabled";
}
