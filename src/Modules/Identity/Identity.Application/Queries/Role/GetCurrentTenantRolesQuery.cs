using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get roles belonging to the current user's tenant (paginated — NOT cached)
/// </summary>
public sealed record GetCurrentTenantRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<RoleListItemResponse>>>;
