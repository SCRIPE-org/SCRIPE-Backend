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
/// Polls the status of a QR login session (called by the desktop browser every 2 seconds).
/// When status = "approved", delivers tokens and transitions to "consumed" (single-use).
/// </summary>
public sealed class CheckQrSessionStatusCommandHandler
    : IRequestHandler<CheckQrSessionStatusCommand, Result<QrSessionStatusResponse>>
{
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly IMapper _mapper;
    private readonly ILogger<CheckQrSessionStatusCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CheckQrSessionStatusCommandHandler"/> class.
    /// </summary>
    public CheckQrSessionStatusCommandHandler(
        IQrLoginSessionRepository sessionRepository,
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryptionService,
        IMapper mapper,
        ILogger<CheckQrSessionStatusCommandHandler> logger
    )
    {
        _sessionRepository = sessionRepository;
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _idEncryptionService = idEncryptionService;
        _mapper = mapper;
        _logger = logger;
    }

    /// <summary>
    /// Handles the check qr session status operation.
    /// </summary>
    public async Task<Result<QrSessionStatusResponse>> Handle(
        CheckQrSessionStatusCommand request,
        CancellationToken ct
    )
    {
        // Decrypt session ID
        var sessionId = _idEncryptionService.TryDecrypt(request.SessionId);
        if (!sessionId.HasValue)
            return Result.Failure<QrSessionStatusResponse>(
                Error.Validation(ErrorCodes.InvalidId, "Invalid session ID")
            );

        var session = await _sessionRepository.GetByIdWithStatusAsync(sessionId.Value, ct);
        if (session is null)
            return Error.NotFound(ErrorCodes.NotFound, "Session not found");

        // Check expiry
        if (session.ExpiresAt < DateTime.UtcNow && session.Status == QrSessionStatus.Pending)
        {
            await _sessionRepository.TryUpdateStatusAsync(
                session.Id,
                QrSessionStatus.Pending,
                QrSessionStatus.Expired,
                ct
            );
            await _unitOfWork.SaveChangesAsync(ct);

            return new QrSessionStatusResponse(
                Status: "expired",
                AccessToken: null,
                ExpiresAt: null,
                ApproverName: null,
                UserProfile: null,
                DefaultRedirectPath: null
            );
        }

        // If approved and tokens available, deliver them (one-time)
        if (session.Status == QrSessionStatus.Approved && session.AccessToken is not null)
        {
            // Transition to consumed so tokens can't be retrieved again
            var transitioned = await _sessionRepository.TryUpdateStatusAsync(
                session.Id,
                QrSessionStatus.Approved,
                QrSessionStatus.Consumed,
                ct
            );

            if (!transitioned)
            {
                // Already consumed by a concurrent poll — return consumed status
                return new QrSessionStatusResponse(
                    Status: "consumed",
                    AccessToken: null,
                    ExpiresAt: null,
                    ApproverName: null,
                    UserProfile: null,
                    DefaultRedirectPath: null
                );
            }

            // Get approver profile for the response
            Identity.Application.DTOs.Admin.AdminResponse? userProfile = null;
            string? approverName = null;
            string defaultRedirectPath = "/";

            if (session.ApprovedByAdminId.HasValue)
            {
                var approverAdmin = await _adminRepository.GetWithRolesAsync(
                    session.ApprovedByAdminId.Value,
                    ct
                );
                if (approverAdmin is not null)
                {
                    userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
                        approverAdmin
                    );
                    approverName = $"{approverAdmin.FirstName} {approverAdmin.LastName}".Trim();
                    defaultRedirectPath = approverAdmin.TenantId.HasValue ? "/" : "/";
                }
            }

            // Capture tokens before clearing from session
            var deliveredAccessToken = session.AccessToken;
            var deliveredTokenExpiresAt = session.TokenExpiresAt;

            // Clear tokens from session after capture (single-use delivery)
            session.AccessToken = null;
            session.RefreshTokenValue = null;
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("QR session {SessionId} tokens delivered", session.Id);

            return new QrSessionStatusResponse(
                Status: "approved",
                AccessToken: deliveredAccessToken,
                ExpiresAt: deliveredTokenExpiresAt,
                ApproverName: approverName,
                UserProfile: userProfile,
                DefaultRedirectPath: defaultRedirectPath
            );
        }

        return new QrSessionStatusResponse(
            Status: session.Status.ToString().ToLowerInvariant(),
            AccessToken: null,
            ExpiresAt: null,
            ApproverName: null,
            UserProfile: null,
            DefaultRedirectPath: null
        );
    }
}
