using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Resets a SignupSession so its plan can be changed without re-registering.
///
/// Operation (atomic within Identity):
///   1. Verify the session is in a changeable state (Pending or AwaitingPayment).
///   2. Capture the old SubscriptionId + CheckoutSessionId for the Host to cancel.
///   3. Clear ActiveCheckoutSessionId / SubscriptionId and reset status to Pending.
///
/// The Host controller then (outside this handler):
///   a. CancelPendingSignupCheckout (Entitlements) to cancel the old sub + Stripe session.
///   b. AssignEditionSelfService   (Entitlements) to create a new sub + Stripe session.
///   c. AttachCheckoutToSignupSession (Identity)  to re-attach the new checkout.
/// </summary>
public sealed class PrepareChangePlanCommandHandler
    : IRequestHandler<PrepareChangePlanCommand, Result<PrepareChangePlanResult>>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<PrepareChangePlanCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrepareChangePlanCommandHandler"/> class.
    /// </summary>
    public PrepareChangePlanCommandHandler(
        ISignupSessionRepository sessions,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ILogger<PrepareChangePlanCommandHandler> logger
    )
    {
        _sessions = sessions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// Handles the prepare change plan operation.
    /// </summary>
    public async Task<Result<PrepareChangePlanResult>> Handle(
        PrepareChangePlanCommand request,
        CancellationToken ct
    )
    {
        var session = await _sessions.GetByRefAsync(request.SignupRef, ct);
        if (session == null)
            return Error.NotFound("session_not_found", "Signup session not found or has expired.");

        if (session.Status is SignupSessionStatus.Consumed or SignupSessionStatus.Active)
            return Error.Conflict(
                "session_completed",
                "This signup has already been completed and cannot be changed."
            );

        if (session.Status is SignupSessionStatus.Failed or SignupSessionStatus.Abandoned)
            return Error.Conflict(
                "session_terminal",
                "This signup session is no longer active. Please start a new signup."
            );

        if (!session.TenantId.HasValue)
            return Error.Problem("no_tenant", "No tenant is associated with this signup session.");

        // Capture old details for Entitlements cancellation
        var oldCheckoutSessionId = session.ActiveCheckoutSessionId;
        var oldSubscriptionId = session.SubscriptionId.HasValue
            ? _idEncryption.Encrypt(session.SubscriptionId.Value)
            : null;
        var encryptedTenantId = _idEncryption.Encrypt(session.TenantId.Value);

        // Reset — the new checkout will re-attach via AttachCheckoutToSignupSessionCommand
        session.Status = SignupSessionStatus.Pending;
        session.ActiveCheckoutSessionId = null;
        session.SubscriptionId = null;
        // BillingCycle/Currency will be re-set in AttachCheckout; leave as-is for now

        await _sessions.UpdateAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "PrepareChangePlan: reset session {SessionId} to Pending for tenant {TenantId}. "
                + "Old checkout: {OldCheckout}",
            session.Id,
            session.TenantId.Value,
            oldCheckoutSessionId
        );

        return new PrepareChangePlanResult(
            TenantId: encryptedTenantId,
            SubscriptionId: oldSubscriptionId,
            OldCheckoutSessionId: oldCheckoutSessionId,
            CustomerEmail: session.Email
        );
    }
}
