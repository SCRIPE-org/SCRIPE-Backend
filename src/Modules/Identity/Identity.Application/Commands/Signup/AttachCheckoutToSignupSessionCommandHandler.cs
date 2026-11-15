using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handles AttachCheckoutToSignupSessionCommand for attaching checkout sessions to self-service signup flows.
///
/// Stores the Stripe checkout session ID as ActiveCheckoutSessionId (the webhook's
/// correlation key — R9: the signupRef never goes to Stripe), snapshots the plan
/// selection, and transitions the session Pending → AwaitingPayment so the
/// reaper/sweep jobs and the status endpoint see the correct state.
/// </summary>
public sealed class AttachCheckoutToSignupSessionCommandHandler(
    ISignupSessionRepository sessions,
    IIdEncryptionService idEncryption,
    IIdentityUnitOfWork unitOfWork,
    ILogger<AttachCheckoutToSignupSessionCommandHandler> logger
) : IRequestHandler<AttachCheckoutToSignupSessionCommand, Result>
{
    /// <summary>
    /// Handles the attach checkout to signup session operation.
    /// </summary>
    public async Task<Result> Handle(
        AttachCheckoutToSignupSessionCommand request,
        CancellationToken ct
    )
    {
        var session = await sessions.GetByRefAsync(request.SignupRef, ct);
        if (session == null)
        {
            logger.LogError(
                "AttachCheckoutToSignupSession: no session for ref hash {RefHash} — "
                    + "checkout {CheckoutSessionId} has no pollable session.",
                request.SignupRef.GetHashCode(),
                request.CheckoutSessionId
            );
            return Error.NotFound("session_not_found", "Signup session not found.");
        }

        if (
            session.Status
            is not (SignupSessionStatus.Pending or SignupSessionStatus.AwaitingPayment)
        )
        {
            logger.LogWarning(
                "AttachCheckoutToSignupSession: session is {Status} — refusing to attach checkout.",
                session.Status
            );
            return Error.Conflict("invalid_state", "Signup session is not awaiting checkout.");
        }

        session.ActiveCheckoutSessionId = request.CheckoutSessionId;
        session.Status = SignupSessionStatus.AwaitingPayment;

        var subscriptionId = idEncryption.TryDecrypt(request.SubscriptionId);
        if (subscriptionId.HasValue)
            session.SubscriptionId = subscriptionId.Value;

        // Opaque snapshot of Entitlements' BillingCycle enum (Monthly=1, Yearly=2) — no cross-module reference
        session.BillingCycle = string.Equals(
            request.BillingCycle,
            "yearly",
            StringComparison.OrdinalIgnoreCase
        )
            ? 2
            : 1;

        if (Enum.TryParse<Core.Domain.Enums.Currency>(request.Currency, true, out var currency))
            session.Currency = (int)currency;

        await sessions.UpdateAsync(session, ct);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation(
            "SignupSession {SessionId} → AwaitingPayment (checkout {CheckoutSessionId})",
            session.Id,
            request.CheckoutSessionId
        );

        return Result.Success();
    }
}
