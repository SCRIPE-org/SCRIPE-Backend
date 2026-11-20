using Core.Application.Common;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get admins belonging to the current user's tenant
/// If current user is system admin (no tenant), returns error
/// </summary>
public sealed record GetCurrentTenantAdminsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<AdminListResponse>>>;
