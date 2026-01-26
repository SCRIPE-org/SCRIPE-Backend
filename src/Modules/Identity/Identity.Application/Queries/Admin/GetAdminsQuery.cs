using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get paginated admins query
/// </summary>
public sealed record GetAdminsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<PagedResult<AdminListResponse>>;
