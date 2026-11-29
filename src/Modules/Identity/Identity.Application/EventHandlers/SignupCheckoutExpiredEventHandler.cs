using AstraFlow.Mediator;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.EventHandlers;

/// <summary>
/// Handles SignupCheckoutExpiredEvent — a self-service checkout session timed out or
/// was explicitly expired. Marks the matching SignupSession Failed so the finalize page
/// shows "Signup didn't complete. Your card was not charged.", and soft-deletes the
/// pending tenant so the subdomain is released for a clean retry (no card was ever charged —
/// the expired event is Stripe's authoritative "this checkout can never complete").
/// </summary>
public sealed class SignupCheckoutExpiredEventHandler
    : INotificationHandler<SignupCheckoutExpiredEvent>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<SignupCheckoutExpiredEventHandler> _logger;

    public SignupCheckoutExpiredEventHandler(
        ISignupSessionRepository sessions,
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        ILogger<SignupCheckoutExpiredEventHandler> logger
    )
    {
        _sessions = sessions;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(SignupCheckoutExpiredEvent notification, CancellationToken ct)
    {
        var session = await _sessions.GetByCheckoutSessionIdAsync(
            notification.CheckoutSessionId,
            ct
        );
        if (session is null)
            return; // Not a signup checkout, or already cleaned up

        // Only an in-flight session can fail; Active/Consumed means payment already won.
        if (
            session.Status
            is not (SignupSessionStatus.AwaitingPayment or SignupSessionStatus.Pending)
        )
            return;

        session.Status = SignupSessionStatus.Failed;
        await _sessions.UpdateAsync(session, ct);

        // Preserve tenant so they can log in and retry payment (Locked Billing Wall)
        if (session.TenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(session.TenantId.Value, ct);
            if (tenant != null)
            {
                _logger.LogInformation(
                    "SignupCheckoutExpired: preserving pending tenant {TenantId} for payment retry.",
                    session.TenantId.Value
                );
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "SignupSession {SessionId} → Failed (checkout {CheckoutSessionId} expired).",
            session.Id,
            notification.CheckoutSessionId
        );
    }
}
