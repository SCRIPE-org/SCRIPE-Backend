using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Get departments with pagination
/// </summary>
public sealed record GetDepartmentsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? BranchId = null,
    bool? IsActive = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<DepartmentListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
}

/// <summary>
/// Get department by ID — cached for 10 minutes
/// </summary>
public sealed record GetDepartmentByIdQuery(string Id)
    : IQuery<Result<DepartmentResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string CacheKey => $"Departments:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
