using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.CancelStripeSubscription;
using Entitlements.Application.Commands.Billing.CreateBillingPortal;
using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetBillingDashboard;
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
    private readonly ISender _mediator;

    public BillingController(ISender mediator) => _mediator = mediator;

    /// <summary>
    /// Create a checkout session for a tenant's pending subscription.
    /// Returns a session ID and URL to redirect the tenant to the hosted checkout page.
    /// Supports explicit gateway override via the GatewayOverride field.
    /// </summary>
    [HttpPost("tenants/{tenantId}/checkout")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(typeof(CheckoutSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateCheckoutSession(
        string tenantId,
        [FromBody] CreateCheckoutRequest request,
        CancellationToken ct = default
    )
    {
        // Parse optional gateway override
        PaymentGatewayType? gatewayOverride = null;
        if (!string.IsNullOrWhiteSpace(request.GatewayOverride))
        {
            if (!Enum.TryParse<PaymentGatewayType>(request.GatewayOverride, true, out var parsed))
                return BadRequest(
                    new
                    {
                        error = $"Unknown gateway: {request.GatewayOverride}. Supported: Stripe, PayPal, Paymob",
                    }
                );
            gatewayOverride = parsed;
        }

        var command = new CreateCheckoutSessionCommand(
            tenantId,
            request.EditionId,
            request.SubscriptionType,
            request.Currency,
            request.PromoCode,
            request.SuccessUrl,
            request.CancelUrl,
            request.GenerateQrCode,
            request.SendToEmail,
            request.TenantName,
            gatewayOverride
        );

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
        CancellationToken ct = default
    )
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
    /// Cancel a tenant's gateway subscription.
    /// Set immediately=true to cancel now, or false to cancel at end of billing period.
    /// Works with Stripe, PayPal, and Paymob subscriptions.
    /// </summary>
    [HttpPost("tenants/{tenantId}/cancel-gateway")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelGatewaySubscription(
        string tenantId,
        [FromBody] CancelGatewaySubscriptionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CancelStripeSubscriptionCommand(tenantId, request.Immediately);
        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
            return NoContent();

        return result.Error.Type == ErrorType.NotFound
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// [DEPRECATED] Use cancel-gateway instead. Kept for backward compatibility.
    /// </summary>
    [HttpPost("tenants/{tenantId}/cancel-stripe")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelStripeSubscription(
        string tenantId,
        [FromBody] CancelGatewaySubscriptionRequest request,
        CancellationToken ct = default
    )
    {
        return await CancelGatewaySubscription(tenantId, request, ct);
    }

    /// <summary>
    /// Create a reusable payment link for admin-assisted / "Contact Sales" workflows.
    /// Admin generates this link and shares it with the tenant to complete payment.
    /// </summary>
    [HttpPost("tenants/{tenantId}/payment-link")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(typeof(PaymentLinkResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreatePaymentLink(
        string tenantId,
        [FromBody] CreatePaymentLinkRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreatePaymentLinkCommand(
            tenantId,
            request.EditionId,
            request.SubscriptionType,
            request.Currency
        );

        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
            return Ok(result.Value);

        return result.Error.Type == ErrorType.NotFound
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get billing dashboard KPIs — MRR, ARR, active subscriptions, churn rate, and revenue trend.
    /// All computation is done server-side.
    /// </summary>
    [HttpGet("dashboard")]
    [PermissionRequired("billing.manage")]
    [ProducesResponseType(typeof(BillingDashboardResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] string? currency = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetBillingDashboardQuery(currency), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }
}
