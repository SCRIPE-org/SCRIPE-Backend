using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;
using Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;
using Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;
using Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;
using Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;
using Entitlements.Application.Queries.TenantPlans.GetTenantPlans;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;

using Entitlements.Application.DTOs;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant Plan management — CRUD for plans a tenant creates for their end-users (Tier 2).
/// Admin-only: tenants manage their own plans through this controller.
/// TenantId is resolved from the JWT context (ICurrentUser), not from query params.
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
    private readonly ISender _mediator;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _enc;

    public TenantPlansController(
        ISender mediator,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IIdEncryptionService enc
    )
    {
        _mediator = mediator;
        _l = localizer;
        _currentUser = currentUser;
        _enc = enc;
    }

    /// <summary>Resolve the tenant ID from JWT context, encrypt it for handler consumption.</summary>
    private string GetEncryptedTenantId()
    {
        var tenantId = _currentUser.EffectiveTenantId
            ?? throw new UnauthorizedAccessException("No tenant context available.");
        return _enc.Encrypt(tenantId);
    }

    // ═══════════════════════════════════════════════════════════════
    // GET LIST
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Get all plans for the current tenant (paginated).</summary>
    [HttpGet]
    [PermissionRequired("tenant_plans.view")]
    [ProducesResponseType(typeof(PagedResult<TenantPlanListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetTenantPlansQuery(GetEncryptedTenantId(), page, pageSize, search, isActive);
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // GET BY ID
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Get a specific plan with features, pricing, and lifecycle data.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("tenant_plans.view")]
    [ProducesResponseType(typeof(TenantPlanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        string id,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantPlanByIdQuery(id, GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // CREATE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Create a new plan with optional features and pricing.</summary>
    [HttpPost]
    [PermissionRequired("tenant_plans.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTenantPlanRequest request,
        CancellationToken ct = default
    )
    {
        var encTenantId = GetEncryptedTenantId();
        var command = new CreateTenantPlanCommand(
            encTenantId,
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.Tagline,
            request.IsPublic,
            request.BadgeText,
            request.Color,
            request.IconName,
            request.MaxSubscribers,
            request.MaxUsers,
            request.AllowMonthly,
            request.AllowYearly,
            request.AllowLifetime,
            request.AllowTrial,
            request.IsSelfServiceEnabled,
            request.IsContactSalesOnly,
            request.TrialDays,
            request.GracePeriodDays,
            request.FallbackPlanId,
            request.TierLevel,
            request.SortOrder,
            request.Features,
            request.Prices
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/v1/tenant-plans/{result.Value}", new { id = result.Value });
    }

    // ═══════════════════════════════════════════════════════════════
    // UPDATE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Update a plan's details, features, and pricing.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("tenant_plans.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateTenantPlanRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTenantPlanCommand(
            id,
            GetEncryptedTenantId(),
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.Tagline,
            request.IsActive,
            request.IsPublic,
            request.BadgeText,
            request.Color,
            request.IconName,
            request.MaxSubscribers,
            request.MaxUsers,
            request.AllowMonthly,
            request.AllowYearly,
            request.AllowLifetime,
            request.AllowTrial,
            request.IsSelfServiceEnabled,
            request.IsContactSalesOnly,
            request.TrialDays,
            request.GracePeriodDays,
            request.FallbackPlanId,
            request.TierLevel,
            request.SortOrder,
            request.Features,
            request.Prices
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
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
        CancellationToken ct = default
    )
    {
        var command = new DeleteTenantPlanCommand(id, GetEncryptedTenantId());
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    // ═══════════════════════════════════════════════════════════════
    // PUBLISH (Draft → Published + Version Snapshot)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Publish a plan, creating an immutable version snapshot.</summary>
    [HttpPost("{id}/publish")]
    [PermissionRequired("tenant_plans.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(
        string id,
        [FromBody] PublishPlanRequest? request = null,
        CancellationToken ct = default
    )
    {
        var command = new PublishTenantPlanCommand(id, GetEncryptedTenantId(), request?.ChangeNotes);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    // ═══════════════════════════════════════════════════════════════
    // ARCHIVE (Published → Archived)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Archive a plan. No new subscriptions allowed; existing ones maintained.</summary>
    [HttpPost("{id}/archive")]
    [PermissionRequired("tenant_plans.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Archive(
        string id,
        CancellationToken ct = default
    )
    {
        var command = new ArchiveTenantPlanCommand(id, GetEncryptedTenantId());
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }
}

/// <summary>Request body for publishing a plan with optional change notes.</summary>
public sealed record PublishPlanRequest(string? ChangeNotes = null);
