using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Overrides.RemoveOverrideCost;
using Entitlements.Application.Commands.Overrides.SetOverrideCost;
using Entitlements.Application.Commands.Pricing.ChangeCurrency;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;
using Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Subscription management endpoints — full lifecycle: assign, change, renew, convert, suspend, resume, cancel.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("subscriptions")]
[Authorize]
[PlatformAdminOnly]
[EnableRateLimiting("per-user")]
public class SubscriptionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ILocalizer _localizer;

    public SubscriptionsController(ISender mediator, ILocalizer localizer)
    {
        _mediator = mediator;
        _localizer = localizer;
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // ASSIGN
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Assign an edition to a tenant (creates a base subscription).</summary>
    [HttpPost("tenants/{tenantId}/subscription")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignEdition(
        string tenantId,
        [FromBody] AssignEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new AssignEditionCommand(
            tenantId,
            request.EditionId,
            request.Type,
            request.EndDate,
            request.ExpiryBehavior,
            request.Currency,
            request.PromoCode,
            request.PromotionId,
            request.SkipPayment
        );
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedResult(
            result,
            result.IsSuccess ? $"/api/v1/subscriptions/{result.Value}" : string.Empty,
            result.IsSuccess ? new { id = result.Value } : null
        );
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // CHANGE PLAN
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Change a tenant's base edition to a different one.</summary>
    [HttpPut("tenants/{tenantId}/subscription")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeEdition(
        string tenantId,
        [FromBody] ChangeEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ChangeEditionCommand(
            tenantId,
            request.EditionId,
            request.Type,
            request.ExpiryBehavior,
            request.Currency,
            request.PromoCode,
            request.PromotionId,
            request.SkipPayment
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // RENEW
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Renew (extend) the current subscription period.</summary>
    [HttpPost("tenants/{tenantId}/subscription/renew")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RenewSubscription(
        string tenantId,
        [FromBody] RenewSubscriptionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new RenewSubscriptionCommand(tenantId, request.Type);
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(
            result,
            new { message = _localizer["subscription.renewSuccess"] }
        );
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // CONVERT TRIAL
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Convert a trial subscription into a real (paid) plan.</summary>
    [HttpPost("tenants/{tenantId}/subscription/convert")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConvertTrial(
        string tenantId,
        [FromBody] ConvertTrialRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ConvertTrialCommand(tenantId, request.Type);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Ok(new { message = _localizer["subscription.convertSuccess"] })
            : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // SUSPEND / RESUME / CANCEL
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Suspend a subscription (admin action for rules violation).</summary>
    [HttpPost("tenants/{tenantId}/subscription/suspend")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SuspendSubscription(
        string tenantId,
        [FromBody] SuspendSubscriptionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SuspendSubscriptionCommand(
            tenantId,
            request.Reason,
            request.UseFallback,
            request.RefundType,
            request.CustomRefundAmount
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Ok(new { message = _localizer["subscription.suspendSuccess"] })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Resume a suspended subscription or restore from a downgraded fallback plan.</summary>
    [HttpPost("tenants/{tenantId}/subscription/resume")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResumeSubscription(
        string tenantId,
        [FromBody] ResumeSubscriptionRequest? request = null,
        CancellationToken ct = default
    )
    {
        var command = new ResumeSubscriptionCommand(tenantId, request?.Type);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Ok(new { message = _localizer["subscription.resumeSuccess"] })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Cancel a subscription permanently.</summary>
    [HttpPost("tenants/{tenantId}/subscription/cancel")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CancelSubscription(
        string tenantId,
        [FromBody] CancelSubscriptionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CancelSubscriptionCommand(
            tenantId,
            request.Reason,
            request.UseFallback,
            request.RefundType,
            request.CustomRefundAmount
        );
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(
            result,
            new { message = _localizer["subscription.cancelSuccess"] }
        );
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // RESYNC PERMISSIONS
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Re-sync tenant permissions from their current edition (data backfill for older tenants).</summary>
    [HttpPost("tenants/{tenantId}/subscription/resync")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResyncPermissions(
        string tenantId,
        CancellationToken ct = default
    )
    {
        var command = new ResyncTenantPermissionsCommand(tenantId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // REVOKE (Legacy)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Revoke (cancel) a subscription by its ID.</summary>
    [HttpDelete("subscriptions/{id}")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RevokeSubscription(string id, CancellationToken ct = default)
    {
        var command = new RevokeSubscriptionCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // DOWNGRADE IMPACT
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Preview the impact of changing to a different edition — shows which resources would overflow.</summary>
    [HttpGet("tenants/{tenantId}/subscription/downgrade-impact")]
    [API.Filters.Resource("editions")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(DowngradeImpactReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDowngradeImpact(
        string tenantId,
        [FromQuery] string targetEditionId,
        CancellationToken ct = default
    )
    {
        var query = new GetDowngradeImpactQuery(tenantId, targetEditionId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // QUERIES
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Get all subscriptions for a tenant (including history).</summary>
    [HttpGet("tenants/{tenantId}/subscriptions")]
    [PermissionRequired("subscriptions.view")]
    [ProducesResponseType(typeof(List<SubscriptionListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantSubscriptions(
        string tenantId,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantSubscriptionsQuery(tenantId, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a specific subscription by ID.</summary>
    [HttpGet("subscriptions/{id}")]
    [PermissionRequired("subscriptions.view")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSubscription(string id, CancellationToken ct = default)
    {
        var query = new GetSubscriptionByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get all active subscriptions across all tenants (for subscriptions overview).</summary>
    [HttpGet("subscriptions")]
    [PermissionRequired("subscriptions.view")]
    [ProducesResponseType(typeof(List<GlobalSubscriptionItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllSubscriptions(
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var query = new GetAllSubscriptionsQuery(sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Export subscriptions as Excel/CSV/PDF with comprehensive filters.</summary>
    [HttpGet("subscriptions/export")]
    [PermissionRequired("subscriptions.view")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportSubscriptions(
        [FromQuery] string format = "excel",
        [FromQuery] string? status = null,
        [FromQuery] string? type = null,
        [FromQuery] string? currency = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        [FromQuery] int? expiringInDays = null,
        [FromQuery] string? edition = null,
        CancellationToken ct = default
    )
    {
        var query = new ExportSubscriptionsQuery(
            format,
            status,
            type,
            currency,
            dateFrom,
            dateTo,
            expiringInDays,
            edition
        );
        var result = await _mediator.Send(query, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // PRICING OPERATIONS
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Change the billing currency for a tenant's active subscription. Recalculates all pricing.</summary>
    [HttpPost("tenants/{tenantId}/subscription/change-currency")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangeCurrency(
        string tenantId,
        [FromBody] ChangeCurrencyRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ChangeCurrencyCommand(tenantId, request.Currency);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Set a cost adjustment on a tenant feature override.</summary>
    [HttpPut("overrides/{overrideId}/cost")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetOverrideCost(
        string overrideId,
        [FromBody] SetOverrideCostRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SetOverrideCostCommand(overrideId, request.AmountUsd, request.Reason);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Remove the cost adjustment from a tenant feature override.</summary>
    [HttpDelete("overrides/{overrideId}/cost")]
    [PermissionRequired("subscriptions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveOverrideCost(
        string overrideId,
        CancellationToken ct = default
    )
    {
        var command = new RemoveOverrideCostCommand(overrideId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Download a professional subscription receipt/invoice PDF for a tenant.</summary>
    [HttpGet("tenants/{tenantId}/subscription/receipt")]
    [PermissionRequired("subscriptions.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSubscriptionReceipt(
        string tenantId,
        CancellationToken ct = default
    )
    {
        var query = new GenerateSubscriptionReceiptQuery(tenantId);
        var result = await _mediator.Send(query, ct);

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }
}

/// <summary>Request body for changing billing currency.</summary>
/// <summary>
/// Represents the ChangeCurrencyRequest type.
/// </summary>
public sealed record ChangeCurrencyRequest(Currency Currency);

/// <summary>Request body for setting override cost adjustment.</summary>
/// <summary>
/// Represents the SetOverrideCostRequest type.
/// </summary>
public sealed record SetOverrideCostRequest(decimal AmountUsd, string? Reason);
