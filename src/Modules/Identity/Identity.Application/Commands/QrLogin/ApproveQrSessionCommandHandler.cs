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
/// Approve a QR login session from an authenticated mobile device.
/// Issues new JWT tokens for the initiating desktop device.
/// Refuses to approve when the approving admin has 2FA enabled (SF-2) — see the
/// IsTwoFactorEnabled check in Handle for why this can't simply return a Requires2FA
/// challenge the way password/magic-link/passkey login do.
/// </summary>
public sealed partial class ApproveQrSessionCommandHandler
    : IRequestHandler<ApproveQrSessionCommand, Result<QrApprovalConfirmation>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IJwtService _jwtService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<ApproveQrSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApproveQrSessionCommandHandler"/> class.
    /// </summary>
    public ApproveQrSessionCommandHandler(
        ICurrentUser currentUser,
        IQrLoginSessionRepository sessionRepository,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IJwtService jwtService,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IAuditService auditService,
        IIdEncryptionService idEncryptionService,
        ILogger<ApproveQrSessionCommandHandler> logger
    )
    {
        _currentUser = currentUser;
        _sessionRepository = sessionRepository;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _jwtService = jwtService;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _auditService = auditService;
        _idEncryptionService = idEncryptionService;
        _logger = logger;
    }

    /// <summary>
    /// Handles the approve qr session operation.
    /// </summary>
    public async Task<Result<QrApprovalConfirmation>> Handle(
        ApproveQrSessionCommand request,
        CancellationToken ct
    )
    {
        var approverId = _currentUser.Id;
        if (!approverId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        // Find the session by token
        var session = await _sessionRepository.GetBySessionTokenAsync(request.SessionToken, ct);
        if (session is null)
            return Error.NotFound(ErrorCodes.NotFound, "QR login session not found");

        // Validate session state
        if (session.ExpiresAt < DateTime.UtcNow)
        {
            await _sessionRepository.TryUpdateStatusAsync(
                session.Id,
                session.Status,
                QrSessionStatus.Expired,
                ct
            );
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Failure<QrApprovalConfirmation>(
                Error.Validation(ErrorCodes.SessionExpired, "QR login session has expired")
            );
        }

        if (session.Status != QrSessionStatus.Pending && session.Status != QrSessionStatus.Scanned)
        {
            return Result.Failure<QrApprovalConfirmation>(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"QR session cannot be approved in current state: {session.Status}"
                )
            );
        }

        // Load the approving admin's data for token generation
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(approverId.Value, ct);
        if (adminWithRoles is null)
            return Error.NotFound(ErrorCodes.NotFound, "Approver admin not found");

        // SF-2: this mints a brand-new, independent access+refresh token pair for a SECOND
        // device (the desktop) purely from the mobile's currently-valid JWT. That JWT proves
        // the mobile session is authenticated, but not that a 2FA challenge was completed for
        // THIS approval — so a 2FA-enabled account's already-open mobile session could hand a
        // fresh, fully-privileged session to a brand-new, unverified device with no second
        // factor at all. This command has no field to collect a fresh TOTP/backup code, and
        // this handler returns approval metadata to the mobile device rather than a
        // TokenResponse to the device being logged in, so there is no existing "Requires2FA"
        // contract to hand off to here the way password/magic-link/passkey login do. Fail
        // closed instead of guessing at a new step-up flow: block the approval and require the
        // new device to complete login directly (password + 2FA, or one of the fixed
        // magic-link/passkey/phone-OTP paths).
        if (adminWithRoles.IsTwoFactorEnabled)
        {
            return Result.Failure<QrApprovalConfirmation>(
                Error.Validation(
                    ErrorCodes.TwoFactorCodeRequired,
                    "Two-factor authentication is enabled on this account. QR sign-in approval isn't available for this account — please log in on the new device directly with your password and 2FA code."
                )
            );
        }

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime permission cache for the approver
        _permissionCache.PrimeCache(
            approverId.Value,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // Generate tokens for the desktop device
        var accessToken = _jwtService.GenerateAdminToken(
            approverId.Value,
            adminWithRoles.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            adminWithRoles.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        // Keep QR's plain-text device description within the refresh-token metadata column.
        var qrDeviceInfo = $"QR Login: {session.InitiatorUserAgent}";
        if (qrDeviceInfo.Length > RefreshToken.MaxDeviceInfoLength)
            qrDeviceInfo = qrDeviceInfo[..RefreshToken.MaxDeviceInfoLength];

        // Store refresh token for the desktop session
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = approverId.Value,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = qrDeviceInfo,
            IpAddress = session.InitiatorIp,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Update session with tokens
        session.ApprovedByAdminId = approverId.Value;
        session.ApprovedAt = DateTime.UtcNow;
        session.AccessToken = accessToken;
        session.RefreshTokenValue = refreshTokenValue;
        session.TokenExpiresAt = DateTime.UtcNow.AddHours(1);

        await _sessionRepository.TryUpdateStatusAsync(
            session.Id,
            session.Status,
            QrSessionStatus.Approved,
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit
        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.QrSessionApproved,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    SessionId = session.Id,
                    ApproverId = approverId.Value,
                    InitiatorIp = session.InitiatorIp,
                }
            ),
            ct
        );

        _logger.LogInformation(
            "QR session {SessionId} approved by admin {AdminId}",
            session.Id,
            approverId.Value
        );

        // Parse user agent for display
        var (browser, os) = ParseUserAgent(session.InitiatorUserAgent);

        return new QrApprovalConfirmation(
            SessionId: _idEncryptionService.Encrypt(session.Id),
            InitiatorIp: session.InitiatorIp ?? "Unknown",
            InitiatorBrowser: browser,
            InitiatorOs: os,
            SessionCreatedAt: session.CreatedAt
        );
    }
}
