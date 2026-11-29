using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Paymob webhook endpoint — part of the Entitlements module (billing subsystem).
///
/// SECURITY:
/// - NO [Authorize] attribute — Paymob sends anonymous POSTs
/// - HMAC-SHA512 signature verification via IPaymentGateway.VerifyWebhookAsync()
/// - Rate limited to 500 req/min/IP to prevent DDoS
/// - Raw body reading (no model binding) to preserve HMAC integrity
///
/// Paymob callback events:
/// - Transaction success → payment completed
/// - Transaction declined → payment failed
/// - Transaction voided → payment voided
/// - Transaction refunded → refund processed
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/paymob-webhooks")]
[BelongsToModule("Entitlements")]
[EnableRateLimiting("webhook")]
public class PaymobWebhooksController : ControllerBase
{
    private readonly ISender _mediator;

    public PaymobWebhooksController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Receives and processes Paymob transaction callbacks.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> HandleWebhook()
    {
        // Read raw body
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync(HttpContext.RequestAborted);

        // Paymob sends HMAC in a query parameter or header
        var hmac =
            HttpContext.Request.Query["hmac"].FirstOrDefault()
            ?? HttpContext.Request.Headers["X-Paymob-HMAC"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(hmac))
        {
            return this.BadRequestError("Missing Paymob HMAC signature");
        }

        var result = await _mediator.Send(new ProcessPaymobWebhookCommand(payload, hmac));

        if (result.IsSuccess)
            return Ok(new { received = true });

        // NOT migrated to this.ErrorResult(result.Error) — intentionally, mirroring
        // StripeWebhooksController. This switch dispatches on specific Error.Code values to
        // control Paymob's retry behavior, which a generic ErrorType→status mapping cannot
        // express:
        //   - InvalidSignature/InvalidEvent/InvalidTenantContext → 400, will never succeed on
        //     retry.
        //   - DirectCheckoutFulfillmentFailed/DirectCheckoutRecoveryFailed → 200 (requiresReview),
        //     acknowledge so Paymob stops retrying; a human needs to reconcile this one.
        //   - DirectCheckoutRecoveryPending/AlreadyProcessing → 200 (recoveryPending), another
        //     in-flight attempt already owns this event; acknowledging prevents a retry storm.
        //   - everything else → 503, an explicit "please retry" signal for genuinely transient
        //     failures.
        // Collapsing this into ErrorResult would drop the 200-to-avoid-retry cases entirely and
        // would only be able to pick one status per ErrorType. See ProcessPaymobWebhookCommandHandler
        // for the Error sources.
        if (
            result.Error.Code
            is "Webhook.InvalidSignature"
                or "Webhook.InvalidEvent"
                or "Webhook.InvalidTenantContext"
        )
            return this.BadRequestError("Invalid Paymob webhook");

        if (
            result.Error.Code
            is "Billing.DirectCheckoutFulfillmentFailed"
                or "Billing.DirectCheckoutRecoveryFailed"
        )
            return Ok(new { received = true, requiresReview = true });

        if (
            result.Error.Code
            is "Billing.DirectCheckoutRecoveryPending"
                or "Billing.DirectCheckoutAlreadyProcessing"
        )
            return Ok(new { received = true, recoveryPending = true });

        return StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            new { error = "Paymob webhook processing unavailable; retry required" }
        );
    }
}
