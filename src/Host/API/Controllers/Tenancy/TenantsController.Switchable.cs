using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

public sealed partial class TenantsController
{
    /// <summary>
    /// Gets active, non-suspended tenants authorized for drill-down or context switching.
    /// </summary>
    /// <param name="search">Optional search filter applied to tenant name or code.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <returns>A paginated list of switchable tenants.</returns>
    [HttpGet("switchable")]
    [OperationalUserOnly]
    [PermissionRequired("tenants.drill_down")]
    [ProducesResponseType(typeof(PagedResult<SwitchableTenantResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSwitchableTenants(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetSwitchableTenantsQuery(search, page, pageSize);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
