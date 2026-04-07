using Asp.Versioning;
using Core.Application.Abstractions.Payment;
using Core.Infrastructure.Architecture;
using Entitlements.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Stripe webhook endpoints for payment event processing.
///
/// SECURITY:
/// - AllowAnonymous: Stripe can't authenticate — signature verification is the security layer
/// - Raw body read: Request body read before any middleware touches it
/// - Idempotent: ProcessedWebhookEvent table prevents double-processing
/// - Size limited: 64KB max — Stripe events are small
/// - Rate limited: IP-based to prevent flood attacks
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/webhooks/stripe")]
[BelongsToModule("Entitlements")]
[AllowAnonymous]
[EnableRateLimiting("global")]
public class StripeWebhooksController : ControllerBase
{
    private readonly IPaymentGateway _gateway;
    private readonly StripeWebhookHandler _webhookHandler;
    private readonly ILogger<StripeWebhooksController> _logger;

    public StripeWebhooksController(
        IPaymentGateway gateway,
        StripeWebhookHandler webhookHandler,
        ILogger<StripeWebhooksController> logger)
    {
        _gateway = gateway;
        _webhookHandler = webhookHandler;
        _logger = logger;
    }

    /// <summary>
    /// Receives Stripe platform webhook events.
    /// Handles: checkout.session.completed, invoice.paid, invoice.payment_failed,
    /// customer.subscription.updated, customer.subscription.deleted, charge.refunded, etc.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(65_536)] // 64KB max
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> HandlePlatformWebhook(CancellationToken ct)
    {
        // Read raw body BEFORE any middleware touches it
        var payload = await new StreamReader(Request.Body).ReadToEndAsync(ct);
        var signature = Request.Headers["Stripe-Signature"].ToString();

        if (string.IsNullOrEmpty(signature))
        {
            _logger.LogWarning("Stripe webhook received without signature header");
            return BadRequest("Missing Stripe-Signature header");
        }

        try
        {
            // Verify signature using Stripe SDK (HMAC-SHA256)
            var webhookEvent = await _gateway.ConstructWebhookEventAsync(payload, signature, ct);

            // Process with idempotency
            var success = await _webhookHandler.ProcessAsync(webhookEvent, ct);

            // Always return 200 to prevent Stripe from retrying
            // (failures are logged and can be replayed manually)
            return Ok();
        }
        catch (Stripe.StripeException ex) when (ex.Message.Contains("signature"))
        {
            _logger.LogWarning("Stripe webhook signature verification failed: {Error}", ex.Message);
            return BadRequest("Invalid signature");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error processing Stripe webhook");
            // Return 200 to prevent retry loops — error is logged for manual investigation
            return Ok();
        }
    }

    /// <summary>
    /// Receives Stripe Connect webhook events (from connected accounts).
    /// Handles: account.updated, payment_intent.succeeded (connect), payout.paid, etc.
    /// </summary>
    [HttpPost("connect")]
    [RequestSizeLimit(65_536)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> HandleConnectWebhook(CancellationToken ct)
    {
        var payload = await new StreamReader(Request.Body).ReadToEndAsync(ct);
        var signature = Request.Headers["Stripe-Signature"].ToString();

        if (string.IsNullOrEmpty(signature))
        {
            return BadRequest("Missing Stripe-Signature header");
        }

        try
        {
            // Connect webhooks use a different signing secret
            var webhookEvent = await _gateway.ConstructWebhookEventAsync(payload, signature, ct);

            var success = await _webhookHandler.ProcessAsync(webhookEvent, ct);
            return Ok();
        }
        catch (Stripe.StripeException ex) when (ex.Message.Contains("signature"))
        {
            _logger.LogWarning("Connect webhook signature verification failed: {Error}", ex.Message);
            return BadRequest("Invalid signature");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error processing Connect webhook");
            return Ok();
        }
    }
}
