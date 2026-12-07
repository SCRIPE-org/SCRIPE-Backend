using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// PayPal webhook endpoint — part of the Entitlements module (billing subsystem).
///
/// SECURITY:
/// - NO [Authorize] attribute — PayPal sends anonymous POSTs
/// - Webhook signature verification via PayPal API (/v1/notifications/verify-webhook-signature)
/// - Rate limited to 500 req/min/IP to prevent DDoS
/// - Raw body reading (no model binding) to preserve signature integrity
///
/// PayPal webhook events:
/// - BILLING.SUBSCRIPTION.ACTIVATED → subscription becomes active
/// - BILLING.SUBSCRIPTION.CANCELLED → subscription cancelled
/// - PAYMENT.SALE.COMPLETED → recurring payment succeeded
/// - PAYMENT.SALE.REFUNDED → payment refunded
/// - CHECKOUT.ORDER.APPROVED → one-time order approved
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/paypal-webhooks")]
[BelongsToModule("Entitlements")]
[EnableRateLimiting("webhook")]
public class PayPalWebhooksController : ControllerBase
{
    private readonly ISender _mediator;

    public PayPalWebhooksController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Receives and processes PayPal webhook events.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> HandleWebhook()
    {
        // Read raw body
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync();

        // Collect PayPal signature headers into a JSON object for the gateway
        var headers = new Dictionary<string, string>
        {
            ["transmission_id"] = HttpContext
                .Request.Headers["PAYPAL-TRANSMISSION-ID"]
                .FirstOrDefault() ?? "",
            ["transmission_time"] = HttpContext
                .Request.Headers["PAYPAL-TRANSMISSION-TIME"]
                .FirstOrDefault() ?? "",
            ["cert_url"] = HttpContext.Request.Headers["PAYPAL-CERT-URL"].FirstOrDefault() ?? "",
            ["auth_algo"] = HttpContext.Request.Headers["PAYPAL-AUTH-ALGO"].FirstOrDefault() ?? "",
            ["transmission_sig"] = HttpContext
                .Request.Headers["PAYPAL-TRANSMISSION-SIG"]
                .FirstOrDefault() ?? "",
        };

        var isMissingSignature = false;
        foreach (var val in headers.Values)
        {
            if (string.IsNullOrEmpty(val))
            {
                isMissingSignature = true;
                break;
            }
        }

        if (isMissingSignature)
        {
            return this.BadRequestError("Missing PayPal webhook signature headers");
        }

        var signatureJson = System.Text.Json.JsonSerializer.Serialize(headers);

        // WebhookIngress RLS elevation is opened strictly AFTER PayPal signature verification
        // succeeds inside ProcessPayPalWebhookCommandHandler (matching Stripe and Paymob).
        var result = await _mediator.Send(new ProcessPayPalWebhookCommand(payload, signatureJson));

        if (result.IsSuccess)
            return Ok(new { received = true });

        // The only failure this handler can produce is a typed Error.Validation on a bad
        // signature (see ProcessPayPalWebhookCommandHandler) — every downstream orchestrator
        // path swallows "not found"/unknown-event cases into Result.Success() to avoid PayPal
        // retry storms. So this is a safe 1:1 ErrorResult migration: still 422 (4xx, no retry),
        // just the standard envelope instead of a hand-rolled { error } shape.
        return this.ErrorResult(result.Error);
    }
}
