using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get all roles with optional filtering (paginated — NOT cached)
/// </summary>
public sealed record GetRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? TenantId = null,
    bool Strict = false
) : IQuery<Result<PagedResult<RoleListItemResponse>>>;
