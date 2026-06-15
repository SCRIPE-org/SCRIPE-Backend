using AstraFlow.Mediator;
using Asp.Versioning;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public endpoint for initiating a Stripe Checkout session during the signup flow.
///
/// Endpoints:
///   POST /api/v1/auth/signup/checkout  → Create a Stripe Checkout session and return its URL
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/signup")]
[EnableRateLimiting("auth")]
[BelongsToModule("Entitlements")]
public class SignupCheckoutController : ControllerBase
{
    private readonly ISender _sender;

    public SignupCheckoutController(ISender sender) => _sender = sender;

    /// <summary>
    /// Create a Stripe Checkout session for a new signup.
    /// Returns the hosted Checkout URL to which the frontend should redirect the user.
    /// </summary>
    [HttpPost("checkout")]
    public async Task<IActionResult> CreateCheckoutSession(
        [FromBody] CreateSignupCheckoutRequest request,
        CancellationToken ct)
    {
        var cmd = new CreateSignupCheckoutSessionCommand(
            request.EditionId,
            request.BillingCycle,
            request.Currency,
            request.ContactEmail,
            request.CompanyName,
            request.SuccessUrl,
            request.CancelUrl);

        var result = await _sender.Send(cmd, ct);

        return result.IsSuccess
            ? Ok(new { checkoutUrl = result.Value })
            : BadRequest(result.Error);
    }
}

// ── Request DTO ────────────────────────────────────────────────────────────────

/// <summary>Request body for <see cref="SignupCheckoutController.CreateCheckoutSession"/>.</summary>
public sealed record CreateSignupCheckoutRequest(
    string EditionId,
    string BillingCycle,
    string Currency,
    string ContactEmail,
    string? CompanyName,
    string SuccessUrl,
    string CancelUrl
);
