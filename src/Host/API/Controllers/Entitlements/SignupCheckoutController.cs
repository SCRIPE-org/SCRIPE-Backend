using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;
using Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public endpoint for initiating a Stripe Checkout session during the signup flow.
///
/// Endpoints:
///   POST /api/v1/auth/signup/checkout  -> Create a Stripe Checkout session and return its URL
///
/// Runtime ownership:
///   The route belongs to the public Auth signup surface. Its handlers use Entitlements
///   services, so it is only supported in monolith or composite Auth/Identity server roles
///   that load both Identity and Entitlements services.
/// </summary>
[RequireSignupRuntime]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/signup")]
[EnableRateLimiting("signup")]
[BelongsToModule("Auth")]
public class SignupCheckoutController : ControllerBase
{
    private readonly ISender _sender;

    public SignupCheckoutController(ISender sender) => _sender = sender;

    /// <summary>
    /// Create a Stripe Checkout session for a new signup.
    /// Returns the hosted Checkout URL to which the frontend should redirect the user.
    /// </summary>
    [HttpPost("checkout")]
    [AllowAnonymous]
    public async Task<IActionResult> CreateCheckoutSession(
        [FromBody] CreateSignupCheckoutRequest request,
        CancellationToken ct = default
    )
    {
        var cmd = new CreateSignupCheckoutSessionCommand(
            request.EditionId,
            request.BillingCycle,
            request.Currency,
            request.ContactEmail,
            request.CompanyName
        );

        var result = await _sender.Send(cmd, ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Return public-safe checkout fulfillment status for the signup completion page.
    /// Browser redirect is never treated as proof of payment.
    /// </summary>
    [HttpGet("checkout/status")]
    [AllowAnonymous]
    [EnableRateLimiting("signup-status")]
    public async Task<IActionResult> GetCheckoutStatus(
        [FromQuery] string sessionId,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new GetSignupCheckoutStatusQuery(sessionId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

// â”€â”€ Request DTO â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>Request body for <see cref="SignupCheckoutController.CreateCheckoutSession"/>.</summary>
/// <summary>
/// Represents the CreateSignupCheckoutRequest type.
/// </summary>
public sealed record CreateSignupCheckoutRequest(
    string EditionId,
    string BillingCycle,
    string Currency,
    string ContactEmail,
    string? CompanyName
);
