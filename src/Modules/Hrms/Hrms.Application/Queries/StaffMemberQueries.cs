using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get staffMembers (Employee Directory) with scoping and pagination
/// </summary>
public sealed record GetStaffMembersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? HomeBranchId = null,
    string? PrimaryDepartmentId = null,
    string? Status = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<StaffMemberListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

/// <summary>
/// Get staffMember by ID (Employee Profile) — cached for 10 minutes
/// </summary>
public sealed record GetStaffMemberByIdQuery(string Id)
    : IQuery<Result<StaffMemberResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"StaffMembers:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Get dated employment lifecycle history for a staff member
/// </summary>
public sealed record GetStaffMemberHistoryQuery(
    string StaffMemberId,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<EmploymentLifecycleChangeResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}
