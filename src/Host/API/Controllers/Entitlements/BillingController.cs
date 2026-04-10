using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing;
using Entitlements.Application.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Billing actions — Stripe Checkout, Billing Portal, and subscription cancellation.
/// Part of the Entitlements module.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/billing")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class BillingController : ControllerBase
{
    private readonly IMediator _mediator;

    public BillingController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Create a Stripe Checkout Session for a tenant's pending subscription.
    /// Returns a session ID and URL to redirect the tenant to Stripe's hosted checkout page.
    /// </summary>
    [HttpPost("tenants/{tenantId}/checkout")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(typeof(CheckoutSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateCheckoutSession(
        string tenantId,
        [FromBody] CreateCheckoutRequest request,
        CancellationToken ct = default)
    {
        var command = new CreateCheckoutSessionCommand(
            tenantId,
            request.EditionId,
            request.SubscriptionType,
            request.Currency,
            request.PromoCode,
            request.SuccessUrl,
            request.CancelUrl);

        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
            return Ok(result.Value);

        return result.Error.Type == ErrorType.NotFound
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a Stripe Billing Portal session for a tenant.
    /// Requires the tenant to have a Stripe customer ID from a previous checkout.
    /// </summary>
    [HttpPost("tenants/{tenantId}/portal")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(typeof(BillingPortalResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateBillingPortal(
        string tenantId,
        [FromBody] CreateBillingPortalRequest request,
        CancellationToken ct = default)
    {
        var command = new CreateBillingPortalCommand(tenantId, request.ReturnUrl);
        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
            return Ok(result.Value);

        return result.Error.Type == ErrorType.NotFound
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Cancel a tenant's Stripe subscription.
    /// Set immediately=true to cancel now, or false to cancel at end of billing period.
    /// </summary>
    [HttpPost("tenants/{tenantId}/cancel-stripe")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelStripeSubscription(
        string tenantId,
        [FromBody] CancelStripeSubscriptionRequest request,
        CancellationToken ct = default)
    {
        var command = new CancelStripeSubscriptionCommand(tenantId, request.Immediately);
        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
            return NoContent();

        return result.Error.Type == ErrorType.NotFound
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
    }
}
