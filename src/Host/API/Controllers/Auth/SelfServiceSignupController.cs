using API.Extensions;
using API.Filters;
using API.Middleware;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Queries.Editions.GetSignupRecommendation;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Signup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Self-service tenant signup endpoints.
///
/// Flow:
///   1. GET  /categories         → List vertical categories for the category picker
///   2. GET  /editions           → List public plans for the plan picker (filtered by category)
///   3. POST /send-otp           → Send 6-digit code to verify email
///   4. POST /verify-otp         → Verify code, get signed verification token
///   5. GET  /check-subdomain    → Check if subdomain is available
///   6. POST /register           → Create tenant + admin + subscription + issue JWT (or checkout URL)
///   7. GET  /status             → Poll SignupSession state (Phase 3)
///   8. POST /complete-session   → Atomic consume of completed session → issue JWT (Phase 3)
///   9. POST /resume             → Resume pending session via resume token (Phase 3)
///  10. POST /abandon            → Abandon a pending session (Phase 3)
///  11. POST /change-plan        → Swap edition/cycle while AwaitingPayment (Phase 3)
///  12. POST /contact-sales      → Submit lead form (Phase 5)
///
/// All endpoints are public (AllowAnonymous). Rate limits:
///   - send-otp: Login policy (3/15 min per email)
///   - verify-otp: Login policy (5/15 min)
///   - register: signup policy (5/min per IP)
///   - categories/editions/check-subdomain: global fallthrough
/// </summary>
[RequireSignupRuntime]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/signup")]
[BelongsToModule("Auth")]
public sealed partial class SelfServiceSignupController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="SelfServiceSignupController"/>.
    /// </summary>
    public SelfServiceSignupController(ISender mediator)
    {
        _mediator = mediator;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? GetCfCountryHeader() => Request.Headers["CF-IPCountry"].FirstOrDefault();

    private string? GetXCountryCodeHeader() => Request.Headers["X-Country-Code"].FirstOrDefault();

    private string? GetDebugCountryHeaderOrQuery() =>
        Request.Query["debugCountry"].FirstOrDefault()
        ?? Request.Headers["X-Debug-Country"].FirstOrDefault();

    private bool IsCloudflareOriginVerified() => HttpContext.IsCloudflareOriginVerified();

    /// <summary>
    /// Returns the visitor's detected country (from Cloudflare/proxy headers),
    /// the recommended currency for that country, real-time exchange rates from USD
    /// for all supported currencies (cached 24h via ICurrencyExchangeService / open.er-api.com),
    /// and whether the detected country has a custom price set for any plan.
    ///
    /// Used by the signup plan-picker to auto-select and display pricing in the
    /// visitor's local currency — exactly as Google Play / Apple App Store do.
    ///
    /// ⚠️ UX only — the backend re-validates currency on every checkout.
    /// </summary>
    [HttpGet("pricing-context")]
    [AllowAnonymous]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(PricingContextResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPricingContext(CancellationToken ct)
    {
        var query = new GetPricingContextQuery(
            IpAddress: GetClientIp(),
            CfCountryHeader: GetCfCountryHeader(),
            XCountryCodeHeader: GetXCountryCodeHeader(),
            DebugCountryHeaderOrQuery: GetDebugCountryHeaderOrQuery(),
            IsCloudflareOriginVerified: IsCloudflareOriginVerified()
        );
        var result = await _mediator.Send(query, ct);
        return Ok(result);
    }

    /// <summary>
    /// List available vertical categories for the signup category picker.
    /// Returns system categories with a "from price" signal in the requested currency.
    /// </summary>
    [HttpGet("categories")]
    [AllowAnonymous]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(IReadOnlyList<PublicCategoryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCategories(
        [FromQuery] string? currency = null,
        [FromQuery] string lang = "en",
        CancellationToken ct = default
    )
    {
        var categories = await _mediator.Send(
            new GetPublicCategoriesQuery(
                Currency: currency,
                Lang: lang,
                IpAddress: GetClientIp(),
                CfCountryHeader: GetCfCountryHeader(),
                XCountryCodeHeader: GetXCountryCodeHeader(),
                DebugCountryHeaderOrQuery: GetDebugCountryHeaderOrQuery(),
                IsCloudflareOriginVerified: IsCloudflareOriginVerified()
            ),
            ct
        );
        return Ok(categories);
    }

    /// <summary>
    /// List public editions (plans) for the signup plan picker.
    /// Returns self-service-enabled system editions filtered by category and currency.
    /// </summary>
    [HttpGet("editions")]
    [AllowAnonymous]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(IReadOnlyList<PublicEditionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEditions(
        [FromQuery] string? categoryId = null,
        [FromQuery] string? currency = null,
        [FromQuery] string lang = "en",
        CancellationToken ct = default
    )
    {
        var editions = await _mediator.Send(
            new GetPublicEditionsQuery(
                CategoryId: categoryId,
                Currency: currency,
                Lang: lang,
                IpAddress: GetClientIp(),
                CfCountryHeader: GetCfCountryHeader(),
                XCountryCodeHeader: GetXCountryCodeHeader(),
                DebugCountryHeaderOrQuery: GetDebugCountryHeaderOrQuery(),
                IsCloudflareOriginVerified: IsCloudflareOriginVerified()
            ),
            ct
        );
        return Ok(editions);
    }

    /// <summary>
    /// Returns the recommended edition tier for a signup prospect based on
    /// Discovery Q1 (vertical), Q2 (team size), and Q3 (priorities).
    ///
    /// Server-side scorer — reads the live edition catalog so recommendations
    /// automatically reflect new editions added to the seeder without any frontend code change.
    ///
    /// Scoring algorithm:
    ///   Base score: 100 per tier level (0=Free, 1=Pro, 2=Ultra, 3=Enterprise)
    ///   +80–350 for team size bands (larger = higher tier gravity)
    ///   +100 per matched priority keyword found in edition feature names/labels
    ///   +100 if vertical (category) matches the edition category exactly
    ///   Contact-sales editions (CheckoutMode=contact-sales) excluded from scoring.
    ///
    /// Returns: { recommendedTier: "free"|"standard"|"enterprise"|"ultimate",
    ///            recommendedEditionName: string, score: int }
    /// </summary>
    [HttpGet("recommendation")]
    [AllowAnonymous]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(SignupRecommendationResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecommendation(
        [FromQuery] string? vertical = null,
        [FromQuery] string? teamSize = null,
        [FromQuery] string? priorities = null,
        [FromQuery] string currency = "USD",
        [FromQuery] string lang = "en",
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetSignupRecommendationQuery(vertical, teamSize, priorities, currency, lang),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }
}
