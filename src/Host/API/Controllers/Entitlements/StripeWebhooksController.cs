using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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
[ApiVersion("1.0")]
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
    [AllowAnonymous]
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
            return this.BadRequestError("Missing Stripe-Signature header");
        }

        // Dispatch to handler (HMAC verification happens inside)
        var result = await _mediator.Send(
            new ProcessStripeWebhookCommand(payload, signatureHeader)
        );

        if (result.IsSuccess)
            return Ok(new { received = true });

        // NOT migrated to this.ErrorResult(result.Error) — intentionally. This switch is not a
        // hand-rolled duplicate of the generic ErrorType→status mapping; it dispatches on
        // specific Error.Code values to control Stripe's retry behavior, which a generic
        // ErrorType mapping cannot express:
        //   - InvalidSignature/InvalidEvent  → 400, will never succeed on retry.
        //   - DirectCheckoutFulfillmentFailed → 200 (requiresReview), acknowledge so Stripe
        //     stops retrying; a human needs to reconcile this one.
        //   - DirectCheckoutRecoveryPending/AlreadyProcessing → 200 (recoveryPending), another
        //     in-flight attempt already owns this event; acknowledging prevents a retry storm.
        //   - everything else (incl. "Webhook.EventAlreadyProcessing", not special-cased here
        //     on purpose) → 500, so Stripe DOES retry a genuinely transient failure.
        // Collapsing this into ErrorResult would drop the 200-to-avoid-retry cases entirely
        // (they'd fall through to whatever their ErrorType maps to) and would only be able to
        // pick one status per ErrorType, which this handler's Paymob-mirrored design doesn't fit.
        // See ProcessStripeWebhookCommandHandler and StripeWebhookEventProcessor for the Error
        // sources; both use typed factories (Validation/Problem), not the raw Error constructor.
        if (result.Error.Code is "Webhook.InvalidSignature" or "Webhook.InvalidEvent")
            return this.BadRequestError("Invalid Stripe webhook");

        if (result.Error.Code == "Billing.DirectCheckoutFulfillmentFailed")
            return Ok(new { received = true, requiresReview = true });

        if (
            result.Error.Code
            is "Billing.DirectCheckoutRecoveryPending"
                or "Billing.DirectCheckoutAlreadyProcessing"
        )
            return Ok(new { received = true, recoveryPending = true });

        return StatusCode(
            StatusCodes.Status500InternalServerError,
            new { error = "Webhook processing failed" }
        );
    }
}
