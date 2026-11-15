using System.Security.Cryptography;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Reject a QR login session — the polling device sees the rejection.
/// </summary>
public sealed class RejectQrSessionCommandHandler : IRequestHandler<RejectQrSessionCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILogger<RejectQrSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RejectQrSessionCommandHandler"/> class.
    /// </summary>
    public RejectQrSessionCommandHandler(
        ICurrentUser currentUser,
        IQrLoginSessionRepository sessionRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILogger<RejectQrSessionCommandHandler> logger
    )
    {
        _currentUser = currentUser;
        _sessionRepository = sessionRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _logger = logger;
    }

    /// <summary>
    /// Handles the reject qr session operation.
    /// </summary>
    public async Task<Result> Handle(RejectQrSessionCommand request, CancellationToken ct)
    {
        var session = await _sessionRepository.GetBySessionTokenAsync(request.SessionToken, ct);
        if (session is null)
            return Error.NotFound(ErrorCodes.NotFound, "QR login session not found");

        if (session.Status != QrSessionStatus.Pending && session.Status != QrSessionStatus.Scanned)
        {
            return Result.Failure(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"QR session cannot be rejected in current state: {session.Status}"
                )
            );
        }

        await _sessionRepository.TryUpdateStatusAsync(
            session.Id,
            session.Status,
            QrSessionStatus.Rejected,
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit
        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.QrSessionRejected,
            System.Text.Json.JsonSerializer.Serialize(
                new { SessionId = session.Id, RejectedBy = _currentUser.Id }
            ),
            ct
        );

        _logger.LogInformation("QR session {SessionId} rejected", session.Id);

        return Result.Success();
    }
}
