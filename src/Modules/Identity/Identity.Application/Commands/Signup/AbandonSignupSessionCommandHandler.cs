using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handles AbandonSignupSessionCommand — marks the session as Abandoned and
/// soft-deletes the newly provisioned tenant (so the subdomain is released).
///
/// The Stripe Checkout Session expiry is best-effort (the Stripe session will
/// auto-expire at its TTL; we don't need to cancel it explicitly, and we don't
/// want to take a Stripe dependency inside Identity.Application).
/// The Host controller or a background job can cancel the Stripe session
/// if needed after this handler returns.
/// </summary>
public sealed class AbandonSignupSessionCommandHandler
    : IRequestHandler<AbandonSignupSessionCommand, Result>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<AbandonSignupSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AbandonSignupSessionCommandHandler"/> class.
    /// </summary>
    public AbandonSignupSessionCommandHandler(
        ISignupSessionRepository sessions,
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        ILogger<AbandonSignupSessionCommandHandler> logger
    )
    {
        _sessions = sessions;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// Handles the abandon signup session operation.
    /// </summary>
    public async Task<Result> Handle(AbandonSignupSessionCommand request, CancellationToken ct)
    {
        var session = await _sessions.GetByRefAsync(request.SignupRef, ct);
        if (session == null)
        {
            // Already cleaned up or invalid — idempotent OK
            return Result.Success();
        }

        if (session.Status is SignupSessionStatus.Consumed or SignupSessionStatus.Active)
        {
            _logger.LogWarning(
                "AbandonSignupSession: cannot abandon a {Status} session. Ref hash: {RefHash}",
                session.Status,
                request.SignupRef.GetHashCode()
            );
            return Error.Conflict(
                "cannot_abandon",
                "This session has already been completed and cannot be abandoned."
            );
        }

        // Already abandoned — idempotent
        if (session.Status == SignupSessionStatus.Abandoned)
            return Result.Success();

        // ── Mark session as abandoned ──
        session.Status = SignupSessionStatus.Abandoned;
        await _sessions.UpdateAsync(session, ct);

        // ── Soft-delete the tenant if one was created ──
        if (session.TenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(session.TenantId.Value, ct);
            if (tenant != null && !tenant.IsDeleted)
            {
                _tenantRepository.Delete(tenant);
                _logger.LogInformation(
                    "AbandonSignupSession: soft-deleted tenant {TenantId} for abandoned session",
                    session.TenantId.Value
                );
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "AbandonSignupSession: session abandoned. TenantId: {TenantId}",
            session.TenantId
        );

        return Result.Success();
    }
}
