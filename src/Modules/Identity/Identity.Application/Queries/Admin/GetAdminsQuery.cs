using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get paginated admins query
/// TenantId: Optional - if provided, returns admins belonging to specific tenant only
///           if null, returns admins based on current user's data scope
/// </summary>
public sealed record GetAdminsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null,
    string? TenantId = null
) : IQuery<PagedResult<AdminListResponse>>;

