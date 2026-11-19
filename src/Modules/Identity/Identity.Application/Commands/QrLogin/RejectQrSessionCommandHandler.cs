using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Reject a QR login session — the polling device sees the rejection.
/// </summary>
/// <remarks>
/// Same tenant rule as approval: the rejecting admin must belong to the session's tenant (platform admin ⇄
/// platform session), so an admin of tenant A can never cancel tenant B's login attempt. The decision is a single
/// conditional UPDATE: it loses against a concurrent approval/expiry instead of overwriting it.
/// </remarks>
public sealed class RejectQrSessionCommandHandler : IRequestHandler<RejectQrSessionCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ILogger<RejectQrSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RejectQrSessionCommandHandler"/> class.
    /// </summary>
    public RejectQrSessionCommandHandler(
        ICurrentUser currentUser,
        IQrLoginSessionRepository sessionRepository,
        IAdminRepository adminRepository,
        IAuditService auditService,
        ILocalizer localizer,
        ILogger<RejectQrSessionCommandHandler> logger
    )
    {
        _currentUser = currentUser;
        _sessionRepository = sessionRepository;
        _adminRepository = adminRepository;
        _auditService = auditService;
        _l = localizer;
        _logger = logger;
    }

    /// <summary>
    /// Handles the reject qr session operation.
    /// </summary>
    public async Task<Result> Handle(RejectQrSessionCommand request, CancellationToken ct)
    {
        var rejecterId = _currentUser.Id;
        if (!rejecterId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var session = await _sessionRepository.GetBySessionTokenAsync(request.SessionToken, ct);
        if (session is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["qrLogin.sessionNotFound"]);

        if (session.Status != QrSessionStatus.Pending && session.Status != QrSessionStatus.Scanned)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, _l["qrLogin.invalidState"])
            );
        }

        var rejecter = await _adminRepository.GetByIdIgnoreFiltersAsync(rejecterId.Value, ct);
        if (rejecter is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["qrLogin.approverUnavailable"]);

        if (session.TenantId != rejecter.TenantId)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["qrLogin.tenantMismatch"]);

        var rejected = await _sessionRepository.TryUpdateStatusAsync(
            session.Id,
            session.Status,
            QrSessionStatus.Rejected,
            ct
        );
        if (!rejected)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.ValidationFailed, _l["qrLogin.invalidState"])
            );
        }

        // Audit
        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.QrSessionRejected,
            System.Text.Json.JsonSerializer.Serialize(
                new { SessionId = session.Id, RejectedBy = rejecterId.Value }
            ),
            ct
        );

        _logger.LogInformation("QR session {SessionId} rejected", session.Id);

        return Result.Success();
    }
}
