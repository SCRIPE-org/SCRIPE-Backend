using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;
using Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;
using Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;
using Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;
using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant Plan Promotion management — promo codes for Tier 2 plans.
/// User-only for CRUD. ValidateCode endpoint is rate-limited for end-user access.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenant-plan-promotions")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("tenant_plan_promotions")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class TenantPlanPromotionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _enc;

    public TenantPlanPromotionsController(
        ISender mediator,
        ICurrentUser currentUser,
        IIdEncryptionService enc
    )
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _enc = enc;
    }

    private string GetEncryptedTenantId()
    {
        var tenantId = _currentUser.EffectiveTenantId
            ?? throw new UnauthorizedAccessException("No tenant context available.");
        return _enc.Encrypt(tenantId);
    }

    /// <summary>Get paginated promotions.</summary>
    [HttpGet]
    [PermissionRequired("tenant_plan_promotions.view")]
    [ProducesResponseType(
        typeof(PagedResult<TenantPlanPromotionListResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantPlanPromotionsQuery(
            GetEncryptedTenantId(),
            page,
            Math.Min(pageSize, 100),
            search
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a promotion by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("tenant_plan_promotions.view")]
    [ProducesResponseType(typeof(TenantPlanPromotionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetTenantPlanPromotionByIdQuery(id, GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new promotion.</summary>
    [HttpPost]
    [PermissionRequired("tenant_plan_promotions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTenantPlanPromotionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateTenantPlanPromotionCommand(
            GetEncryptedTenantId(),
            request.TenantPlanId,
            request.Code,
            request.Description,
            request.DiscountType,
            request.DiscountValue,
            request.MaxRedemptions,
            request.StartsAt ?? DateTime.UtcNow,
            request.ExpiresAt,
            request.MinimumAmount,
            request.ApplicableCycles,
            request.IsAutoApplied,
            request.IsStackable
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Created($"/api/v1/tenant-plan-promotions/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update a promotion.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("tenant_plan_promotions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateTenantPlanPromotionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTenantPlanPromotionCommand(
            id,
            GetEncryptedTenantId(),
            request.TenantPlanId,
            request.Code,
            request.Description,
            request.DiscountType,
            request.DiscountValue,
            request.MaxRedemptions,
            request.StartsAt,
            request.ExpiresAt,
            request.IsActive,
            request.MinimumAmount,
            request.ApplicableCycles,
            request.IsAutoApplied,
            request.IsStackable
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }

    /// <summary>Delete a promotion.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("tenant_plan_promotions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteTenantPlanPromotionCommand(id, GetEncryptedTenantId());
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }

    /// <summary>
    /// Validate a promo code (end-user facing).
    /// Rate-limited to prevent brute-force enumeration.
    /// </summary>
    [HttpPost("validate")]
    [EnableRateLimiting("Login")] // Extra rate limiting for promo validation
    [AllowAnonymous] // Override OperationalUserOnly for this endpoint — accessible to end-users
    [ProducesResponseType(typeof(TenantPlanPromotionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ValidateCode(
        [FromBody] ValidatePromotionCodeRequest request,
        CancellationToken ct = default
    )
    {
        string? encryptedTenantId;
        string? tenantCode = null;

        if (_currentUser.EffectiveTenantId.HasValue)
        {
            // Authenticated callers are locked to their effective tenant context.
            encryptedTenantId = _enc.Encrypt(_currentUser.EffectiveTenantId.Value);
        }
        else if (
            !string.IsNullOrWhiteSpace(request.TenantId)
            || !string.IsNullOrWhiteSpace(request.TenantCode)
        )
        {
            encryptedTenantId = request.TenantId;
            tenantCode = request.TenantCode;
        }
        else
        {
            return this.BadRequestError(
                "Tenant context (TenantId or TenantCode) is required to validate a promotion code."
            );
        }

        var command = new ValidateTenantPromotionCodeCommand(
            encryptedTenantId,
            request.Code,
            request.TenantPlanId,
            tenantCode
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
