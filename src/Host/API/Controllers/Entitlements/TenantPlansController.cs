using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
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
/// Tenant Plan management — allows tenants to create and manage plans for their end-users.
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

    public TenantPlansController(IMediator mediator) => _mediator = mediator;

    /// <summary>Get all plans for a tenant.</summary>
    [HttpGet]
    [PermissionRequired("tenant_plans.view")]
    [ProducesResponseType(typeof(List<TenantPlanListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlans(
        [FromQuery] string tenantId,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GetTenantPlansQuery(tenantId, includeInactive), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get plan details with features.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("tenant_plans.view")]
    [ProducesResponseType(typeof(TenantPlanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlan(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTenantPlanByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new plan.</summary>
    [HttpPost]
    [PermissionRequired("tenant_plans.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreatePlan(
        [FromQuery] string tenantId,
        [FromBody] CreateTenantPlanRequest request,
        CancellationToken ct = default)
    {
        var command = new CreateTenantPlanCommand(
            tenantId, request.Name, request.Description,
            request.Price, request.Currency, request.BillingCycle,
            request.PaymentMode, request.TrialDays, request.SortOrder,
            request.IsDefault, request.Features);

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/tenant-plans/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update a plan.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("tenant_plans.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePlan(
        string id,
        [FromBody] UpdateTenantPlanRequest request,
        CancellationToken ct = default)
    {
        var command = new UpdateTenantPlanCommand(
            id, request.Name, request.Description, request.Price,
            request.Currency, request.BillingCycle, request.PaymentMode,
            request.TrialDays, request.SortOrder, request.IsDefault,
            request.IsActive);

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Delete a plan (soft delete).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("tenant_plans.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePlan(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteTenantPlanCommand(id), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Set features on a plan.</summary>
    [HttpPut("{id}/features")]
    [PermissionRequired("tenant_plans.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPlanFeatures(
        string id,
        [FromBody] List<CreatePlanFeatureRequest> features,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new SetPlanFeaturesCommand(id, features), ct);
        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
