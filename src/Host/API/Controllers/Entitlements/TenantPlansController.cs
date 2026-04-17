using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant Plan management — CRUD for plans a tenant creates for their end-users (Tier 2).
/// Admin-only: tenants manage their own plans through this controller.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenant-plans")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class TenantPlansController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILocalizer _l;

    public TenantPlansController(IMediator mediator, ILocalizer localizer)
    {
        _mediator = mediator;
        _l = localizer;
    }

    // ═══════════════════════════════════════════════════════════════
    // GET LIST
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Get all plans for the current tenant (paginated).</summary>
    [HttpGet]
    [PermissionRequired("tenant_plans.view")]
    [ProducesResponseType(typeof(PagedResult<TenantPlanListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetTenantPlansQuery(tenantId, page, pageSize, search, isActive);
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // GET BY ID
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Get a specific plan with all feature definitions.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("tenant_plans.view")]
    [ProducesResponseType(typeof(TenantPlanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        string id,
        [FromQuery] string tenantId,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantPlanByIdQuery(id, tenantId);
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // CREATE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Create a new plan for a tenant.</summary>
    [HttpPost]
    [PermissionRequired("tenant_plans.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromQuery] string tenantId,
        [FromBody] CreateTenantPlanRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateTenantPlanCommand(
            tenantId,
            request.Name,
            request.Description,
            request.Price,
            request.Currency,
            request.BillingCycle,
            request.IsPublic,
            request.TrialDays,
            request.MaxUsers,
            request.SortOrder,
            request.Features
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/v1/tenant-plans/{result.Value}?tenantId={tenantId}", new { id = result.Value });
    }

    // ═══════════════════════════════════════════════════════════════
    // UPDATE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Update a plan's details and feature list.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("tenant_plans.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string id,
        [FromQuery] string tenantId,
        [FromBody] UpdateTenantPlanRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTenantPlanCommand(
            id,
            tenantId,
            request.Name,
            request.Description,
            request.Price,
            request.Currency,
            request.BillingCycle,
            request.IsActive,
            request.IsPublic,
            request.TrialDays,
            request.MaxUsers,
            request.SortOrder,
            request.Features
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                Core.Application.Common.ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    // ═══════════════════════════════════════════════════════════════
    // DELETE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Soft-delete a plan. Blocked if there are active subscribers.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("tenant_plans.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        string id,
        [FromQuery] string tenantId,
        CancellationToken ct = default
    )
    {
        var command = new DeleteTenantPlanCommand(id, tenantId);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                Core.Application.Common.ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }
}
