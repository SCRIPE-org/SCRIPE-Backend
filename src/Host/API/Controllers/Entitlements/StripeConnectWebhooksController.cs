using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Stripe Connect webhook endpoint — receives Connect-specific events.
///
/// SECURITY (OWASP / ASVS / PCI DSS):
/// - NO [Authorize] — Stripe sends anonymous POSTs (by design)
/// - HMAC-SHA256 signature verification via IStripeConnectService.VerifyAndParseWebhook()
/// - Separate webhook secret from the regular Stripe webhook (ConnectWebhookSecret)
/// - Raw body reading (no model binding) to preserve HMAC signature integrity
/// - Request size limit (1MB) to prevent DoS via oversized payloads (OWASP A04)
/// - Stripe-Signature header required (OWASP A07: replay prevention via timestamp)
/// - No sensitive data (card numbers, bank info) ever touches this endpoint — PCI DSS SAQ-A
///
/// COMPLIANCE:
/// - OWASP A03: Input validation (signature + payload size)
/// - OWASP A04: Design — resource limit on request body
/// - OWASP A07: Security misconfiguration — HMAC verification
/// - ASVS V13.2: RESTful web service — structured error responses
/// - PCI DSS Req 6.5.10: Protect against known vulnerabilities
///
/// IMPORTANT: Must return 200 quickly — Stripe retries on non-2xx.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/stripe-connect-webhooks")]
[BelongsToModule("Entitlements")]
[EnableRateLimiting("webhook")]
[RequestSizeLimit(1_048_576)] // 1MB max — DoS protection
public class StripeConnectWebhooksController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ILogger<StripeConnectWebhooksController> _logger;

    public StripeConnectWebhooksController(
        ISender mediator,
        ILogger<StripeConnectWebhooksController> logger
    )
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Receives Connect-specific webhook events (account.updated, payout.paid, etc.).
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> HandleConnectWebhook()
    {
        // OWASP A07: Log source IP for audit trail (never log payload body — may contain PII)
        var sourceIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync();

        // ASVS V13.2.1: Validate required headers
        var signatureHeader = HttpContext.Request.Headers["Stripe-Signature"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            _logger.LogWarning(
                "Connect webhook rejected: missing Stripe-Signature header from {SourceIp}",
                sourceIp
            );
            return this.BadRequestError("Missing Stripe-Signature header");
        }

        var result = await _mediator.Send(
            new ProcessConnectWebhookCommand(payload, signatureHeader)
        );

        if (result.IsSuccess)
        {
            return Ok(new { received = true });
        }

        _logger.LogWarning(
            "Connect webhook processing failed from {SourceIp}: {Error}",
            sourceIp,
            result.Error.Message
        );

        // ProcessConnectWebhookCommandHandler's only failure path is a typed Error.Validation
        // on a bad/unparseable signature — every other branch (unknown account, unknown event,
        // etc.) returns Result.Success() to avoid Stripe retry storms. Safe 1:1 ErrorResult
        // migration: still 422 (4xx, no retry), just the standard envelope.
        return this.ErrorResult(result.Error);
    }
}
