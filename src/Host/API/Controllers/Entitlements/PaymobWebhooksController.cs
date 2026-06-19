using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Core.Infrastructure.Architecture;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using Core.Application.Common;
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
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> HandleWebhook()
    {
        // Read raw body
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync(HttpContext.RequestAborted);

        // Paymob sends HMAC in a query parameter or header
        var hmac = HttpContext.Request.Query["hmac"].FirstOrDefault()
                ?? HttpContext.Request.Headers["X-Paymob-HMAC"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(hmac))
        {
            return BadRequest(new { error = "Missing Paymob HMAC signature" });
        }

        var result = await _mediator.Send(
            new ProcessPaymobWebhookCommand(payload, hmac));

        if (result.IsSuccess)
            return Ok(new { received = true });

        if (result.Error.Code is "Webhook.InvalidSignature" or "Webhook.InvalidEvent" or "Webhook.InvalidTenantContext")
            return BadRequest(new { error = "Invalid Paymob webhook" });

        if (result.Error.Code is "Billing.DirectCheckoutFulfillmentFailed" or "Billing.DirectCheckoutRecoveryFailed")
            return Ok(new { received = true, requiresReview = true });

        if (result.Error.Code is "Billing.DirectCheckoutRecoveryPending" or "Billing.DirectCheckoutAlreadyProcessing")
            return Ok(new { received = true, recoveryPending = true });

        return StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            new { error = "Paymob webhook processing unavailable; retry required" });
    }
}
