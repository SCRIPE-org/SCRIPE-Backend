using Core.Application.Common;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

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
) : IQuery<Result<PagedResult<AdminListResponse>>>;
