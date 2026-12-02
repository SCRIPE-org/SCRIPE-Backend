using API.Extensions;
using API.Handlers;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Signup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="SelfServiceSignupController"/> covering OTP verification, subdomain checks, registration, and sales leads.
/// </summary>
public sealed partial class SelfServiceSignupController
{
    /// <summary>
    /// Send signup email verification OTP. Always returns 200 (enumeration-safe).
    /// </summary>
    [HttpPost("send-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendOtp(
        [FromBody] SendSignupOtpRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new SendSignupOtpCommand(body.Email), ct);

        // Always 200 — enumeration-safe (avoid reading result.Value when result.IsFailure)
        return result.IsSuccess
            ? this.ToIdempotentOkResult(result)
            : Ok(new OtpSendResponse(true, null, null));
    }

    /// <summary>
    /// Verify signup OTP code. Returns a signed verification token on success.
    /// </summary>
    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(SignupOtpVerificationResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyOtp(
        [FromBody] VerifySignupOtpRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new VerifySignupOtpCommand(body.Email, body.Code), ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Check if a subdomain is available for registration.
    /// </summary>
    [HttpGet("check-subdomain")]
    [AllowAnonymous]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(SubdomainCheckResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckSubdomain(
        [FromQuery] string subdomain,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new CheckSubdomainAvailabilityQuery(subdomain), ct);

        return Ok(result);
    }

    /// <summary>
    /// Register a new tenant via self-service signup.
    ///
    /// Free editions:  Creates tenant, admin, subscription, issues JWT immediately.
    ///                 Returns { mode: "active", accessToken, ... }
    ///
    /// Trial/Paid:     Creates tenant + admin (Identity tx), then creates PendingPayment
    ///                 subscription + Stripe Checkout Session (Entitlements tx).
    ///                 Returns { mode: "checkout", checkoutUrl, signupRef }
    ///                 On Phase-2 failure the Phase-1 tenant is compensated (soft-deleted).
    ///
    /// Contact-sales:  Returns 422 — must use POST /contact-sales instead.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("signup")]
    [ProducesResponseType(typeof(SelfServiceSignupResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Register(
        [FromBody] SelfServiceSignupRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new RegisterSelfServiceSagaCommand(
                Request: body,
                IpAddress: GetClientIp(),
                UserAgent: Request.Headers.UserAgent.ToString(),
                CfCountryHeader: GetCfCountryHeader(),
                XCountryCodeHeader: GetXCountryCodeHeader(),
                DebugCountryHeaderOrQuery: GetDebugCountryHeaderOrQuery(),
                IsCloudflareOriginVerified: IsCloudflareOriginVerified()
            ),
            ct
        );

        if (!result.IsSuccess)
        {
            // checkout_init_failed is deliberately NOT routed through the generic ErrorResult
            // mapping: it reports a downstream Stripe outage as 503 — a status the shared
            // Error/ErrorType model has no slot for (Error.Problem is ErrorType.Failure, which
            // ErrorResultExtensions/ErrorResponse.FromError maps to 500, not 503).
            if (result.Error.Code == "checkout_init_failed")
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { error = "checkout_init_failed", message = result.Error.Message }
                );
            }
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Submit a contact-sales lead for a prospect interested in an enterprise edition.
    ///
    /// Deduplication: same email+company within 7 days returns existing lead ID (200, isDuplicate=true).
    /// Daily cap:     1 000 system-wide leads/day — returns 429 when exceeded.
    /// </summary>
    [HttpPost("contact-sales")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(SubmitContactSalesLeadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ContactSales(
        [FromBody] ContactSalesRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new SubmitContactSalesLeadCommand(
                CompanyName: body.CompanyName,
                ContactName: body.ContactName,
                Email: body.Email,
                Phone: body.Phone,
                EditionKey: body.EditionKey,
                Message: body.Message,
                BusinessType: body.BusinessType,
                TeamSize: body.TeamSize,
                PrimaryPriority: body.PrimaryPriority
            ),
            ct
        );

        if (!result.IsSuccess)
        {
            // daily_cap_exceeded is a rate limit (429) — a status the shared Error/ErrorType
            // model has no slot for, so it's kept as a hand-rolled special case.
            if (result.Error.Code == "daily_cap_exceeded")
                return StatusCode(StatusCodes.Status429TooManyRequests, result.Error);
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }
}
