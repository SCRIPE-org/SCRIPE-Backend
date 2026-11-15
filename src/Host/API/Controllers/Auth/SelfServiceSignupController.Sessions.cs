using API.Extensions;
using API.Handlers;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Signup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="SelfServiceSignupController"/> covering checkout session status polling, completion, and resumption.
/// </summary>
public sealed partial class SelfServiceSignupController
{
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

        return this.ToIdempotentOkResult(result);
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
        return this.ToIdempotentOkResult(result, new { success = true });
    }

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
}
