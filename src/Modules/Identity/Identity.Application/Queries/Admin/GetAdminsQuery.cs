using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get paginated admins query - returns admins based on current user's data scope
/// </summary>
public sealed record GetAdminsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<PagedResult<AdminListResponse>>>;

/// <summary>
/// Get admins for a specific tenant by tenant ID
/// Used in tenant detail page to show tenant-specific admins
/// </summary>
public sealed record GetAdminsByTenantIdQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<PagedResult<AdminListResponse>>>;

/// <summary>
/// Get admins belonging to the current user's tenant
/// If current user is system admin (no tenant), returns error
/// </summary>
public sealed record GetMyTenantAdminsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<PagedResult<AdminListResponse>>>;
