using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Polls the status of a QR login session (called by the desktop browser every 2–3 seconds) and,
/// exactly once, hands an approved session over to the polling device.
/// </summary>
/// <remarks>
/// <para>
/// <b>Exactly-once collection.</b> When the session is <c>Approved</c> and unexpired the handler flips it to
/// <c>Consumed</c> with ONE conditional UPDATE. Only the winner of that update mints the initiating device's
/// access + refresh tokens (for the approving admin, through the same issuer used by magic link / phone OTP);
/// concurrent or later polls see <c>consumed</c> and get nothing. Because tokens are minted at this moment —
/// never stored on the session — an abandoned or expired approval leaves no secret behind and no refresh
/// token to revoke. An <c>Approved</c> session past <c>ExpiresAt</c> is never collectable (it is moved to
/// <c>Expired</c>).
/// </para>
/// <para>
/// <b>Delivery.</b> The access token travels in the response body; the refresh token is returned in the
/// non-serialized <see cref="QrSessionStatusResponse.RefreshToken"/> so the controller can place it in the
/// httpOnly refresh cookie (same contract as every other login endpoint).
/// </para>
/// <para>
/// <b>Re-validation at collection.</b> Between approval and collection the approver may have been deactivated,
/// locked out (<c>LockoutEnd</c>), or their tenant suspended; all gates run again and a tenant mismatch with the
/// session is refused. 2FA: see <see cref="ApproveQrSessionCommandHandler"/> — approval is itself performed from a
/// signed-in (2FA-completed) session, so the 2FA gate is deliberately not repeated for the polling device.
/// </para>
/// </remarks>
public sealed class CheckQrSessionStatusCommandHandler
    : IRequestHandler<CheckQrSessionStatusCommand, Result<QrSessionStatusResponse>>
{
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILocalizer _l;
    private readonly ILogger<CheckQrSessionStatusCommandHandler> _logger;
    private readonly IAuditService? _auditService;
    private readonly PasswordlessSessionIssuer _sessionIssuer;

    /// <summary>
    /// Initializes a new instance of the <see cref="CheckQrSessionStatusCommandHandler"/> class.
    /// </summary>
    public CheckQrSessionStatusCommandHandler(
        IQrLoginSessionRepository sessionRepository,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IJwtService jwtService,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        ITwoFactorPendingTicketService twoFactorTickets,
        IIdEncryptionService idEncryptionService,
        IMapper mapper,
        ILocalizer localizer,
        ILogger<CheckQrSessionStatusCommandHandler> logger,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null
    )
    {
        _sessionRepository = sessionRepository;
        _adminRepository = adminRepository;
        _idEncryptionService = idEncryptionService;
        _l = localizer;
        _logger = logger;
        _auditService = auditService;
        _sessionIssuer = new PasswordlessSessionIssuer(
            adminRepository,
            refreshTokenRepository,
            jwtService,
            unitOfWork,
            adminSecurityService,
            permissionCache,
            mapper,
            twoFactorTickets,
            localizer,
            subscriptionStatusProvider,
            sessionIssuerService
        );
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
                Error.Validation(ErrorCodes.InvalidId, _l["qrLogin.invalidSessionId"])
            );

        var session = await _sessionRepository.GetByIdWithStatusAsync(sessionId.Value, ct);
        if (session is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["qrLogin.sessionNotFound"]);

        // Expiry first: nothing — least of all tokens — is ever released for an expired session.
        if (
            session.ExpiresAt <= DateTime.UtcNow
            && session.Status
                is QrSessionStatus.Pending
                    or QrSessionStatus.Scanned
                    or QrSessionStatus.Approved
        )
        {
            await _sessionRepository.TryUpdateStatusAsync(
                session.Id,
                session.Status,
                QrSessionStatus.Expired,
                ct
            );
            return StatusOnly("expired");
        }

        if (session.Status != QrSessionStatus.Approved)
            return StatusOnly(session.Status.ToString().ToLowerInvariant());

        // ── Approved & live: exactly-once collection ─────────────────────────────
        // Atomic Approved → Consumed. The loser of a concurrent poll (or any later poll) gets "consumed".
        var won = await _sessionRepository.TryUpdateStatusAsync(
            session.Id,
            QrSessionStatus.Approved,
            QrSessionStatus.Consumed,
            ct
        );
        if (!won || session.ApprovedByAdminId is not { } approverId)
            return StatusOnly("consumed");

        // Re-validate the approving admin at the moment of delivery.
        var admin = await _adminRepository.GetWithRolesAsync(approverId, ct);
        if (admin is null || admin.IsDeleted)
            return Error.Unauthorized(ErrorCodes.NotFound, _l["qrLogin.approverUnavailable"]);

        if (admin.Tenant is { IsActive: false })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);

        if (admin.Tenant?.IsSuspended == true)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        if (!admin.IsActive || !admin.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        if (session.TenantId != admin.TenantId)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["qrLogin.tenantMismatch"]);

        // Keep QR's plain-text device description within the refresh-token metadata column.
        var deviceInfo = $"QR Login: {session.InitiatorUserAgent}";
        if (deviceInfo.Length > RefreshToken.MaxDeviceInfoLength)
            deviceInfo = deviceInfo[..RefreshToken.MaxDeviceInfoLength];

        var issued = await _sessionIssuer.IssueAsync(
            admin,
            twoFactorSource: "qr-login",
            staySignedIn: false,
            deviceInfo: deviceInfo,
            ipAddress: session.InitiatorIp,
            ct: ct,
            secondFactorSatisfied: true, // approval was performed from a signed-in (2FA-completed) session
            preloadedAdminWithRoles: admin
        );
        if (!issued.IsSuccess)
            return Result.Failure<QrSessionStatusResponse>(issued.Error);

        var tokens = issued.Value;

        if (_auditService is not null)
        {
            try
            {
                await _auditService.LogLoginAttemptAsync(
                    admin.Username,
                    true,
                    true,
                    "QR login",
                    CancellationToken.None
                );
            }
            catch
            {
                // Non-fatal telemetry: session already minted.
            }
        }

        _logger.LogInformation("QR session {SessionId} tokens delivered", session.Id);

        return new QrSessionStatusResponse(
            Status: "approved",
            AccessToken: tokens.AccessToken,
            ExpiresAt: tokens.ExpiresAt,
            ApproverName: $"{admin.FirstName} {admin.LastName}".Trim(),
            UserProfile: tokens.UserProfile,
            DefaultRedirectPath: tokens.DefaultRedirectPath,
            RefreshToken: tokens.RefreshToken,
            StaySignedIn: false,
            SubscriptionStatus: tokens.SubscriptionStatus,
            GracePhase: tokens.GracePhase,
            EditionName: tokens.EditionName,
            MustChangePassword: tokens.MustChangePassword,
            RequireMfaEnrollment: tokens.RequireMfaEnrollment
        );
    }

    private static QrSessionStatusResponse StatusOnly(string status) =>
        new(
            Status: status,
            AccessToken: null,
            ExpiresAt: null,
            ApproverName: null,
            UserProfile: null,
            DefaultRedirectPath: null
        );
}
