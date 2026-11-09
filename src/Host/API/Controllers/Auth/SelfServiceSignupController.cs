using API.Extensions;
using API.Filters;
using API.Handlers;
using API.Middleware;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using Entitlements.Application.Queries.Editions.GetSignupRecommendation;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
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
public class SelfServiceSignupController : ControllerBase
{
    private readonly ISender _mediator;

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

    // ── Pricing context ────────────────────────────────────────────────────────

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

    // ── Step 1a: Category picker ──────────────────────────────────────────────

    /// <summary>
    /// List available vertical categories for the signup category picker.
    /// Returns system categories with a "from price" signal in the requested currency.
    /// </summary>
    [HttpGet("categories")]
    [AllowAnonymous]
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

    // ── Step 1b: Plan picker ──────────────────────────────────────────────────

    /// <summary>
    /// List public editions (plans) for the signup plan picker.
    /// Returns self-service-enabled system editions filtered by category and currency.
    /// </summary>
    [HttpGet("editions")]
    [AllowAnonymous]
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

    // ── Step 2: Email verification ────────────────────────────────────────────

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
    public async Task<IActionResult> VerifyOtp(
        [FromBody] VerifySignupOtpRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new VerifySignupOtpCommand(body.Email, body.Code), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // ── Step 3: Subdomain check ───────────────────────────────────────────────

    /// <summary>
    /// Check if a subdomain is available for registration.
    /// </summary>
    [HttpGet("check-subdomain")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SubdomainCheckResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckSubdomain(
        [FromQuery] string subdomain,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new CheckSubdomainAvailabilityQuery(subdomain), ct);

        return Ok(result);
    }

    // ── Step 4: Register ──────────────────────────────────────────────────────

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
            //
            // contact_sales_required (ErrorType.Validation -> 422 via the generic mapping) has
            // been migrated below. Verified against SCRIPE-Frontend (src/modules/shared/auth/
            // signup): no code reads the literal "contact_sales_required" or "checkout_init_failed"
            // error strings — useSignupProvisioning.ts's register()/changePlan() catch blocks only
            // read err.message, and the contact-sales UI step is chosen pre-emptively from
            // edition.checkoutMode at plan-selection time, never from this endpoint's rejection.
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

    // ── Phase 3: Session Management ───────────────────────────────────────────

    /// <summary>
    /// Poll the SignupSession state by signupRef.
    /// Frontend polls every 3s → 10s after 60s (G7).
    /// Returns: "pending" | "awaiting_payment" | "active" | "failed" | "consumed" | "abandoned" | "unknown"
    /// </summary>
    [HttpGet("status")]
    [AllowAnonymous]
    [EnableRateLimiting("signup-status")]
    [ProducesResponseType(typeof(SignupStatusResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus([FromQuery] string @ref, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(@ref))
            return this.BadRequestError("ref_required");

        var result = await _mediator.Send(new GetSignupStatusQuery(@ref), ct);
        return Ok(result);
    }

    /// <summary>
    /// Atomic single-use session consumption — issues JWT after successful Stripe payment.
    /// Returns 409 if already consumed (idempotent — client should redirect to login).
    /// </summary>
    [HttpPost("complete-session")]
    [AllowAnonymous]
    [EnableRateLimiting("signup")]
    [ProducesResponseType(typeof(SignupCompleteResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CompleteSession(
        [FromBody] CompleteSignupSessionRequest body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new ConsumeSignupSessionCommand(
                body.SignupRef,
                Request.Headers.UserAgent.ToString(),
                ip
            ),
            ct
        );

        if (!result.IsSuccess)
        {
            // "already_consumed" is Error.Conflict in the handler, which ErrorResult already
            // maps to 409 — the old special case was redundant with the generic mapping.
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Abandon a pending signup session.
    /// Soft-deletes the tenant and marks the Stripe Checkout Session as expired.
    /// </summary>
    [HttpPost("abandon")]
    [AllowAnonymous]
    [EnableRateLimiting("signup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Abandon(
        [FromBody] AbandonSignupSessionRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new AbandonSignupSessionCommand(body.SignupRef), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(new { success = true });
    }

    // ── Phase 3b: Resume ─────────────────────────────────────────────────────

    /// <summary>
    /// Validate a signup session by its ref and return the stored plan snapshot.
    /// Used by the signup wizard to show a "Resume your signup?" modal when the
    /// user returns to /signup with an existing ref in sessionStorage.
    ///
    /// Returns 200 with the session info for Pending/AwaitingPayment states.
    /// Returns 404 when the ref is unknown, hard-deleted, or in a terminal state.
    /// </summary>
    [HttpPost("resume")]
    [AllowAnonymous]
    [EnableRateLimiting("signup-status")]
    [ProducesResponseType(typeof(ResumeSessionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resume(
        [FromBody] ResumeSignupSessionRequest body,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(body.ResumeToken))
            return this.BadRequestError("ref_required");

        var result = await _mediator.Send(new ResumeSignupSessionQuery(body.ResumeToken), ct);
        if (result == null)
            return this.NotFoundError("session_not_found");

        return Ok(result);
    }

    // ── Phase 3c: Change Plan ─────────────────────────────────────────────────

    /// <summary>
    /// Change the selected plan while a signup session is still awaiting payment.
    ///
    /// Orchestration (mirrors POST /register saga):
    ///   1. Identity:     PrepareChangePlan    — resets session to Pending, captures old IDs.
    ///   2. Entitlements: CancelPendingSignupCheckout — soft-deletes old sub + expires Stripe session.
    ///   3. Entitlements: AssignEditionSelfService    — creates new PendingPayment sub + Stripe session.
    ///   4. Identity:     AttachCheckoutToSignupSession — re-attaches new checkout to the session.
    ///
    /// The signupRef is unchanged — the finalize page continues polling the same ref.
    /// Returns the new Stripe checkout URL for the frontend to redirect to.
    /// </summary>
    [HttpPost("change-plan")]
    [AllowAnonymous]
    [EnableRateLimiting("signup")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ChangePlan(
        [FromBody] ChangePlanRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new ChangePlanSagaCommand(
                SignupRef: body.SignupRef,
                NewEditionId: body.NewEditionId,
                BillingCycle: body.BillingCycle,
                SubmittedCurrency: body.Currency,
                IpAddress: GetClientIp(),
                CfCountryHeader: GetCfCountryHeader(),
                XCountryCodeHeader: GetXCountryCodeHeader(),
                DebugCountryHeaderOrQuery: GetDebugCountryHeaderOrQuery(),
                IsCloudflareOriginVerified: IsCloudflareOriginVerified()
            ),
            ct
        );

        if (!result.IsSuccess)
        {
            // checkout_init_failed reports a downstream Stripe outage as 503 — a status the
            // shared Error/ErrorType model has no slot for (ErrorType.Failure maps to 500).
            if (result.Error.Code == "checkout_init_failed")
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { error = "checkout_init_failed", message = result.Error.Message }
                );
            }
            return this.ErrorResult(result.Error);
        }

        return Ok(new { checkoutUrl = result.Value.CheckoutUrl });
    }

    // ── Phase 5: Contact-sales lead ──────────────────────────────────────────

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

    // ── Discovery Recommendation Engine ──────────────────────────────────────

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
