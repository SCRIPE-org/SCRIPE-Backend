// FILE-EXCEPTION: file length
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

// ═══════════════════════════════════════════════════════════════════════════
// Create QR Session
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// Creates a new QR login session with a cryptographically random token.
/// No authentication required — this is the initiating device (desktop browser).
/// Session expires in 5 minutes.
/// </summary>
public sealed class CreateQrSessionCommandHandler
    : IRequestHandler<CreateQrSessionCommand, Result<QrSessionCreatedResponse>>
{
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<CreateQrSessionCommandHandler> _logger;

    public CreateQrSessionCommandHandler(
        IQrLoginSessionRepository sessionRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryptionService,
        ILogger<CreateQrSessionCommandHandler> logger
    )
    {
        _sessionRepository = sessionRepository;
        _unitOfWork = unitOfWork;
        _idEncryptionService = idEncryptionService;
        _logger = logger;
    }

    public async Task<Result<QrSessionCreatedResponse>> Handle(
        CreateQrSessionCommand request,
        CancellationToken ct
    )
    {
        // Generate cryptographically random session token (64 bytes, base64url)
        var tokenBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(tokenBytes);
        var sessionToken = Convert
            .ToBase64String(tokenBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        // Parse tenant ID if provided
        Guid? tenantId = null;
        if (
            !string.IsNullOrEmpty(request.TenantId)
            && Guid.TryParse(request.TenantId, out var parsed)
        )
            tenantId = parsed;

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = sessionToken,
            Status = QrSessionStatus.Pending,
            InitiatorIp = request.IpAddress,
            InitiatorUserAgent = request.UserAgent,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            TenantId = tenantId,
        };

        await _sessionRepository.AddAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var encryptedSessionId = _idEncryptionService.Encrypt(session.Id);

        // Deep link URL for QR code
        var qrUrl = $"scripe://qr-login?token={sessionToken}";

        _logger.LogInformation("QR login session created: {SessionId}", session.Id);

        return new QrSessionCreatedResponse(
            SessionId: encryptedSessionId,
            SessionToken: sessionToken,
            QrUrl: qrUrl,
            ExpiresAt: session.ExpiresAt
        );
    }
}

// ═══════════════════════════════════════════════════════════════════════════
// Poll QR Session Status
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// Polls the status of a QR login session (called by the desktop browser every 2 seconds).
/// When status = "approved", delivers tokens and transitions to "consumed" (single-use).
/// </summary>
public sealed class CheckQrSessionStatusQueryHandler
    : IRequestHandler<CheckQrSessionStatusQuery, Result<QrSessionStatusResponse>>
{
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly IMapper _mapper;
    private readonly ILogger<CheckQrSessionStatusQueryHandler> _logger;

    public CheckQrSessionStatusQueryHandler(
        IQrLoginSessionRepository sessionRepository,
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryptionService,
        IMapper mapper,
        ILogger<CheckQrSessionStatusQueryHandler> logger
    )
    {
        _sessionRepository = sessionRepository;
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _idEncryptionService = idEncryptionService;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<Result<QrSessionStatusResponse>> Handle(
        CheckQrSessionStatusQuery request,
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

// ═══════════════════════════════════════════════════════════════════════════
// Approve QR Session
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// Approve a QR login session from an authenticated mobile device.
/// Issues new JWT tokens for the initiating desktop device.
/// Refuses to approve when the approving admin has 2FA enabled (SF-2) — see the
/// IsTwoFactorEnabled check in Handle for why this can't simply return a Requires2FA
/// challenge the way password/magic-link/passkey login do.
/// </summary>
public sealed class ApproveQrSessionCommandHandler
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

    private static (string? Browser, string? Os) ParseUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return (null, null);

        string? browser = null;
        string? os = null;

        // Simple user agent parsing for display
        if (
            userAgent.Contains("Chrome", StringComparison.OrdinalIgnoreCase)
            && !userAgent.Contains("Edg", StringComparison.OrdinalIgnoreCase)
        )
            browser = "Chrome";
        else if (userAgent.Contains("Firefox", StringComparison.OrdinalIgnoreCase))
            browser = "Firefox";
        else if (
            userAgent.Contains("Safari", StringComparison.OrdinalIgnoreCase)
            && !userAgent.Contains("Chrome", StringComparison.OrdinalIgnoreCase)
        )
            browser = "Safari";
        else if (userAgent.Contains("Edg", StringComparison.OrdinalIgnoreCase))
            browser = "Edge";

        if (userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase))
            os = "Windows";
        else if (userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase))
            os = "macOS";
        else if (userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase))
            os = "Linux";
        else if (userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase))
            os = "Android";
        else if (
            userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase)
        )
            os = "iOS";

        return (browser, os);
    }
}

// ═══════════════════════════════════════════════════════════════════════════
// Reject QR Session
// ═══════════════════════════════════════════════════════════════════════════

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
