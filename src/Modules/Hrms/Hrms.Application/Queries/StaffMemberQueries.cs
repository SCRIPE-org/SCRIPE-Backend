using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get staffMembers with pagination
/// </summary>
public sealed record GetStaffMembersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<StaffMemberListResponse>>>;

/// <summary>
/// Get staffMember by ID — cached for 10 minutes
/// </summary>
public sealed record GetStaffMemberByIdQuery(string Id)
    : IQuery<Result<StaffMemberResponse>>,
        ICacheable
{
    public string CacheKey => $"StaffMembers:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
