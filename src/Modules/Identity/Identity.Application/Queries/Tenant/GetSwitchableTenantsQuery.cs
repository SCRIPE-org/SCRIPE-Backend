using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Query returning active, non-suspended tenants the current administrator is authorized to switch or drill down into.
/// </summary>
public sealed record GetSwitchableTenantsQuery(
    string? Search = null,
    int Page = 1,
    int PageSize = 50
) : IQuery<Result<PagedResult<SwitchableTenantResponse>>>;
