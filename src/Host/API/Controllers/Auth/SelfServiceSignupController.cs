using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Self-service tenant signup endpoints.
///
/// Flow:
///   1. GET  /editions           → List public plans for the plan picker
///   2. POST /send-otp           → Send 6-digit code to verify email
///   3. POST /verify-otp         → Verify code, get signed verification token
///   4. GET  /check-subdomain    → Check if subdomain is available
///   5. POST /register           → Create tenant + admin + subscription + issue JWT
///
/// All endpoints are public (AllowAnonymous). Rate limits:
///   - send-otp: 3/15 min per email (Login policy)
///   - verify-otp: 5/15 min (Login policy)
///   - register: 5/min per IP (Login policy)
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/signup")]
[BelongsToModule("Auth")]
public class SelfServiceSignupController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IPublicEditionProvider _editionProvider;

    public SelfServiceSignupController(
        ISender mediator,
        IPublicEditionProvider editionProvider)
    {
        _mediator = mediator;
        _editionProvider = editionProvider;
    }

    /// <summary>
    /// List public editions (plans) for the signup plan picker.
    /// Returns self-service-enabled system editions with pricing info.
    /// </summary>
    [HttpGet("editions")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<PublicEditionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEditions(CancellationToken ct)
    {
        var editions = await _editionProvider.GetPublicEditionsAsync(ct);
        return Ok(editions);
    }

    /// <summary>
    /// Send signup email verification OTP. Always returns 200 (enumeration-safe).
    /// </summary>
    [HttpPost("send-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendOtp(
        [FromBody] SendSignupOtpRequest body,
        CancellationToken ct)
    {
        var result = await _mediator.Send(
            new SendSignupOtpCommand(body.Email),
            ct);

        // Always 200 — enumeration-safe
        return Ok(result.Value);
    }

    /// <summary>
    /// Verify signup OTP code. Returns a signed verification token on success.
    /// </summary>
    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(SignupOtpVerificationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyOtp(
        [FromBody] VerifySignupOtpRequest body,
        CancellationToken ct)
    {
        var result = await _mediator.Send(
            new VerifySignupOtpCommand(body.Email, body.Code),
            ct);

        if (!result.IsSuccess)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Check if a subdomain is available for registration.
    /// </summary>
    [HttpGet("check-subdomain")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SubdomainCheckResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckSubdomain(
        [FromQuery] string subdomain,
        CancellationToken ct)
    {
        var result = await _mediator.Send(
            new CheckSubdomainAvailabilityQuery(subdomain),
            ct);

        return Ok(result);
    }

    /// <summary>
    /// Register a new tenant via self-service signup.
    /// Creates tenant, admin, subscription, issues JWT.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("signup")]
    [ProducesResponseType(typeof(SelfServiceSignupResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(
        [FromBody] SelfServiceSignupRequest body,
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new RegisterTenantSelfServiceCommand(
                EditionId: body.EditionId,
                BillingCycle: body.BillingCycle,
                Currency: body.Currency,
                PromoCode: body.PromoCode,
                FullName: body.FullName,
                Email: body.Email,
                Password: body.Password,
                AcceptTerms: body.AcceptTerms,
                MarketingOptIn: body.MarketingOptIn,
                EmailVerificationToken: body.EmailVerificationToken,
                WorkspaceName: body.WorkspaceName,
                Subdomain: body.Subdomain,
                Username: body.Username,
                Region: body.Region,
                DefaultLocale: body.DefaultLocale,
                Timezone: body.Timezone,
                DeviceInfo: Request.Headers.UserAgent.ToString(),
                IpAddress: ip
            ),
            ct);

        if (!result.IsSuccess)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }
}
