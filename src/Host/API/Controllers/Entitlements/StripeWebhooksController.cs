using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Core.Infrastructure.Architecture;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using Core.Application.Common;
namespace API.Controllers;

/// <summary>
/// Stripe webhook endpoint — part of the Entitlements module (billing subsystem).
/// 
/// SECURITY:
/// - NO [Authorize] attribute — Stripe sends anonymous POSTs
/// - HMAC signature verification via IPaymentGateway.VerifyWebhookAsync()
/// - Rate limited to 500 req/min/IP to prevent DDoS on HMAC verification
/// - Raw body reading (no model binding) to preserve signature integrity
/// 
/// IMPORTANT: This controller MUST return 200 quickly — Stripe will retry on non-2xx.
/// </summary>
[ApiController]
[Route("api/stripe-webhooks")]
[BelongsToModule("Entitlements")]
[EnableRateLimiting("webhook")]
public class StripeWebhooksController : ControllerBase
{
    private readonly ISender _mediator;

    public StripeWebhooksController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Receives and processes Stripe webhook events.
    /// Stripe sends events like checkout.session.completed, invoice.paid, etc.
    /// </summary>
    /// <returns>200 OK if processed (or gracefully rejected), 400 if signature invalid.</returns>
    [HttpPost]
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> HandleWebhook()
    {
        // Read raw body — MUST NOT use model binding (breaks HMAC signature)
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync(HttpContext.RequestAborted);

        // Extract Stripe-Signature header
        var signatureHeader = HttpContext.Request.Headers["Stripe-Signature"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return BadRequest(new { error = "Missing Stripe-Signature header" });
        }

        // Dispatch to handler (HMAC verification happens inside)
        var result = await _mediator.Send(
            new ProcessStripeWebhookCommand(payload, signatureHeader));

        if (result.IsSuccess)
            return Ok(new { received = true });

        if (result.Error.Code is "Webhook.InvalidSignature" or "Webhook.InvalidEvent")
            return BadRequest(new { error = "Invalid Stripe webhook" });

        if (result.Error.Code == "Billing.DirectCheckoutFulfillmentFailed")
            return Ok(new { received = true, requiresReview = true });

        if (result.Error.Code is "Billing.DirectCheckoutRecoveryPending" or "Billing.DirectCheckoutAlreadyProcessing")
            return Ok(new { received = true, recoveryPending = true });

        return StatusCode(
            StatusCodes.Status500InternalServerError,
            new { error = "Webhook processing failed" });
    }
}
