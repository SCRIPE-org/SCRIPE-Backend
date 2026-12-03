using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get staffAssignments with pagination
/// </summary>
public sealed record GetStaffAssignmentsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<StaffAssignmentListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

/// <summary>
/// Get staffAssignment by ID — cached for 10 minutes
/// </summary>
public sealed record GetStaffAssignmentByIdQuery(string Id)
    : IQuery<Result<StaffAssignmentResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"StaffAssignments:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
