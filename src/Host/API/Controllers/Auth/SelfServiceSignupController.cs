using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Entitlements.Application.Commands.Subscriptions.CancelPendingSignupCheckout;
using Entitlements.Application.Commands.Leads.SubmitContactSalesLead;
using Entitlements.Application.Queries.Editions.GetSignupRecommendation;
using Asp.Versioning;
using API.Helpers;
using API.Handlers;
using API.Middleware;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;

using Entitlements.Domain.Entities;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/signup")]
[BelongsToModule("Auth")]
public class SelfServiceSignupController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IPublicEditionProvider _editionProvider;
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly IGeoLocationService _geoLocation;
    private readonly GeoIpOptions _geoOptions;
    private readonly ILogger<SelfServiceSignupController> _logger;

    public SelfServiceSignupController(
        ISender mediator,
        IPublicEditionProvider editionProvider,
        ICurrencyExchangeService exchangeService,
        IGeoLocationService geoLocation,
        IOptions<GeoIpOptions> geoOptions,
        ILogger<SelfServiceSignupController> logger)
    {
        _mediator = mediator;
        _editionProvider = editionProvider;
        _exchangeService = exchangeService;
        _geoLocation = geoLocation;
        _geoOptions = geoOptions.Value;
        _logger = logger;
    }

    /// <summary>
    /// Resolve the visitor's ISO-3166 country — trusted headers first (Cloudflare edge,
    /// then proxy / debug override when enabled), then a free IP-geolocation fallback.
    /// UX-only: the billing currency is always re-derived + validated server-side at checkout.
    /// </summary>
    private async Task<string?> ResolveCountryAsync(CancellationToken ct)
    {
        // CF/proxy headers are only trusted when the request passed Cloudflare origin verification.
        var originVerified = HttpContext.IsCloudflareOriginVerified();

        var fromHeaders = GeoIpHelper.DetectCountryFromHeaders(Request, _geoOptions, originVerified);
        if (!string.IsNullOrWhiteSpace(fromHeaders))
            return fromHeaders;

        var clientIp = GeoIpHelper.GetClientIp(Request);
        return await _geoLocation.GetCountryFromIpAsync(clientIp, ct);
    }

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
        var countryCode = await ResolveCountryAsync(ct);
        var detectedCurrency = CountryCurrencyMap.Resolve(countryCode);

        // Fetch real-time exchange rates from USD → all supported currencies (cached 24h)
        Dictionary<Currency, decimal> ratesFromUsd;
        try
        {
            ratesFromUsd = await _exchangeService.GetAllRatesAsync(Currency.USD);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch exchange rates for pricing-context; using 1:1 fallback");
            ratesFromUsd = [];
        }

        var supportedCurrencies = CurrencyMeta.All.Select(c =>
        {
            var currencyEnum = Enum.TryParse<Currency>(c.Code, out var e) ? e : Currency.USD;
            var rateFromUsd = ratesFromUsd.TryGetValue(currencyEnum, out var r) ? r : 1m;
            return new SupportedCurrencyDto(
                Code: c.Code,
                Symbol: c.Symbol,
                NameEn: c.NameEn,
                NameAr: c.NameAr,
                RateFromUsd: rateFromUsd
            );
        }).ToList();

        return Ok(new PricingContextResponse(
            DetectedCountry: countryCode,
            RecommendedCurrency: detectedCurrency.ToString(),
            SupportedCurrencies: supportedCurrencies
        ));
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
        [FromQuery] string currency = "USD",
        [FromQuery] string lang = "en",
        CancellationToken ct = default)
    {
        var categories = await _editionProvider.GetPublicCategoriesAsync(currency, lang, ct);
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
        [FromQuery] string currency = "USD",
        [FromQuery] string lang = "en",
        CancellationToken ct = default)
    {
        // Note: categoryId here is the category KEY slug (e.g. "general"),
        // not the encrypted ID. The category picker sends the key.
        var editions = await _editionProvider.GetPublicEditionsAsync(categoryId, currency, lang, ct);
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

    // ── Step 3: Subdomain check ───────────────────────────────────────────────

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
    /// Contact-sales:  Returns 400 — must use POST /contact-sales instead.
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
        var result = await _mediator.Send(new RegisterSelfServiceSagaCommand(
            Request: body,
            IpAddress: HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent: Request.Headers.UserAgent.ToString(),
            GeoIpCountry: await ResolveCountryAsync(ct)
        ), ct);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "contact_sales_required")
            {
                return BadRequest(new { error = "contact_sales_required", message = result.Error.Message });
            }
            if (result.Error.Code == "checkout_init_failed")
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "checkout_init_failed", message = result.Error.Message });
            }
            return BadRequest(result.Error);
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
    public async Task<IActionResult> GetStatus(
        [FromQuery] string @ref,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(@ref))
            return BadRequest(new { error = "ref_required" });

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
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CompleteSession(
        [FromBody] CompleteSignupSessionRequest body,
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new ConsumeSignupSessionCommand(body.SignupRef, Request.Headers.UserAgent.ToString(), ip),
            ct);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "already_consumed")
                return Conflict(result.Error);
            return BadRequest(result.Error);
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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Abandon(
        [FromBody] AbandonSignupSessionRequest body,
        CancellationToken ct)
    {
        var result = await _mediator.Send(new AbandonSignupSessionCommand(body.SignupRef), ct);
        if (!result.IsSuccess)
            return BadRequest(result.Error);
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
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.ResumeToken))
            return BadRequest(new { error = "ref_required" });

        var result = await _mediator.Send(new ResumeSignupSessionQuery(body.ResumeToken), ct);
        if (result == null)
            return NotFound(new { error = "session_not_found" });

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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ChangePlan(
        [FromBody] ChangePlanRequest body,
        CancellationToken ct)
    {
        // ── 1. Reset the Identity session ──
        var prepareResult = await _mediator.Send(
            new PrepareChangePlanCommand(body.SignupRef), ct);

        if (!prepareResult.IsSuccess)
            return BadRequest(prepareResult.Error);

        var prep = prepareResult.Value;

        // ── 2. Cancel old Entitlements sub + Stripe session (best-effort) ──
        if (!string.IsNullOrEmpty(prep.SubscriptionId) || !string.IsNullOrEmpty(prep.OldCheckoutSessionId))
        {
            await _mediator.Send(
                new CancelPendingSignupCheckoutCommand(prep.SubscriptionId, prep.OldCheckoutSessionId),
                ct);
        }

        // ── 3. Resolve checkout mode for the new edition ──
        var checkoutMode = "checkout";
        var country = await ResolveCountryAsync(ct);
        var expectedCurrency = CountryCurrencyMap.Resolve(country);
        var currency = expectedCurrency.ToString();

        if (!string.IsNullOrWhiteSpace(body.Currency) && !string.Equals(body.Currency, currency, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("ChangePlan: Currency mismatch. Submitted: {Submitted}, Locked: {Locked} for Country: {Country}. Enforcing locked currency.", body.Currency, currency, country);
        }

        try
        {
            var editions = await _editionProvider.GetPublicEditionsAsync(null, currency, "en", ct);
            var matchingEdition = editions?.FirstOrDefault(e =>
                e.Id.Equals(body.NewEditionId, StringComparison.OrdinalIgnoreCase));
            if (matchingEdition != null)
                checkoutMode = matchingEdition.CheckoutMode?.ToLowerInvariant() ?? "checkout";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "ChangePlan: failed to resolve checkout mode for edition {EditionId}; defaulting to 'checkout'",
                body.NewEditionId);
        }

        if (checkoutMode is "free" or "contact-sales")
            return BadRequest(new
            {
                error = "invalid_edition",
                message = "This edition cannot be selected via change-plan. Use register or contact-sales."
            });

        // ── 4. Create new Entitlements subscription + Stripe session ──
        var assignResult = await _mediator.Send(
            new AssignEditionSelfServiceCommand(
                TenantId: prep.TenantId,
                EditionId: body.NewEditionId,
                Currency: expectedCurrency,
                BillingCycle: body.BillingCycle,
                CheckoutMode: checkoutMode,
                CustomerEmail: prep.CustomerEmail
            ), ct);

        if (!assignResult.IsSuccess)
        {
            _logger.LogError(
                "ChangePlan: edition assignment failed for tenant {TenantId}: {Error}",
                prep.TenantId, assignResult.Error.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new
                {
                    error = "checkout_init_failed",
                    message = "Unable to initialize checkout. Please try again in a few moments."
                });
        }

        var assign = assignResult.Value;
        if (string.IsNullOrEmpty(assign.CheckoutUrl) || string.IsNullOrEmpty(assign.CheckoutSessionId))
        {
            _logger.LogError(
                "ChangePlan: assign succeeded but returned no checkout URL for tenant {TenantId}.",
                prep.TenantId);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "checkout_init_failed", message = "Unable to initialize checkout." });
        }

        // ── 5. Attach new checkout to the SignupSession ──
        var attachResult = await _mediator.Send(
            new AttachCheckoutToSignupSessionCommand(
                SignupRef: body.SignupRef,
                CheckoutSessionId: assign.CheckoutSessionId,
                SubscriptionId: assign.SubscriptionId,
                BillingCycle: body.BillingCycle,
                Currency: currency
            ), ct);

        if (!attachResult.IsSuccess)
        {
            _logger.LogError(
                "ChangePlan: failed to attach checkout {SessionId} to session: {Error}",
                assign.CheckoutSessionId, attachResult.Error.Message);

            // Compensate: cancel the just-created subscription + session
            await _mediator.Send(
                new CancelPendingSignupCheckoutCommand(assign.SubscriptionId, assign.CheckoutSessionId),
                ct);

            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new
                {
                    error = "checkout_init_failed",
                    message = "Unable to complete plan change. Please try again."
                });
        }

        return Ok(new { checkoutUrl = assign.CheckoutUrl });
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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ContactSales(
        [FromBody] ContactSalesRequest body,
        CancellationToken ct)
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
            ), ct);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "daily_cap_exceeded")
                return StatusCode(StatusCodes.Status429TooManyRequests, result.Error);
            return BadRequest(result.Error);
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
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GetSignupRecommendationQuery(vertical, teamSize, priorities, currency, lang),
            ct);

        if (!result.IsSuccess)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }
}
