using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Approve a QR login session from an authenticated mobile device (the "approver").
/// </summary>
/// <remarks>
/// <para>
/// <b>What approval does.</b> It only marks the session <c>Approved</c> for the approving admin
/// (one conditional UPDATE — two approvers racing can never both win). No token is minted or stored
/// here: the initiating device's access + refresh tokens are issued at the moment it collects the
/// approved session, exactly once (<see cref="CheckQrSessionStatusCommandHandler"/>). Consequently there
/// are no session-bound secrets at rest and nothing to clean up for abandoned/expired sessions.
/// </para>
/// <para>
/// <b>Tenant isolation.</b> The session lookup bypasses the ambient tenant filter (the session may belong
/// to another tenant than the caller's context). The session's tenant must equal the approver's own
/// tenant: a tenant admin may approve sessions of THEIR tenant, a platform admin (<c>TenantId == null</c>)
/// only platform sessions (<c>TenantId == null</c>). Cross-tenant approval is always refused (403).
/// </para>
/// <para>
/// <b>Account health &amp; 2FA (SF-2 decision).</b> The approver must be active, activated and not locked
/// out (<c>LockoutEnd</c>); the same checks run again when the device collects. Approving is an
/// action taken from an already-authenticated session of that admin, which — for an account with 2FA enabled —
/// can only exist because the admin completed the second factor (password/SSO/magic link/OTP all park a
/// 2FA-enabled account behind <c>Requires2FA</c> before any JWT exists). The approval is therefore
/// itself a strong, deliberate authenticated action, so a 2FA-enabled approver is NOT blocked and no
/// <c>Requires2FA</c> challenge is attempted on the initiating device (it has no way to present one: the
/// desktop only polls). The initiating device receives its tokens on the poll that follows the approval.
/// The approval prompt shows the initiator's IP/browser/OS so the admin can refuse look-alike requests.
/// </para>
/// </remarks>
public sealed partial class ApproveQrSessionCommandHandler
    : IRequestHandler<ApproveQrSessionCommand, Result<QrApprovalConfirmation>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILocalizer _l;
    private readonly ILogger<ApproveQrSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApproveQrSessionCommandHandler"/> class.
    /// </summary>
    public ApproveQrSessionCommandHandler(
        ICurrentUser currentUser,
        IQrLoginSessionRepository sessionRepository,
        IAdminRepository adminRepository,
        IAuditService auditService,
        IIdEncryptionService idEncryptionService,
        ILocalizer localizer,
        ILogger<ApproveQrSessionCommandHandler> logger
    )
    {
        _currentUser = currentUser;
        _sessionRepository = sessionRepository;
        _adminRepository = adminRepository;
        _auditService = auditService;
        _idEncryptionService = idEncryptionService;
        _l = localizer;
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
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        // Live (unexpired, not deleted) session by token — tenant filter bypassed on purpose.
        var session = await _sessionRepository.GetBySessionTokenAsync(request.SessionToken, ct);
        if (session is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["qrLogin.sessionNotFound"]);

        if (session.Status != QrSessionStatus.Pending && session.Status != QrSessionStatus.Scanned)
        {
            return Result.Failure<QrApprovalConfirmation>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["qrLogin.invalidState"])
            );
        }

        // Approver identity + health (read-only, filters bypassed: tenant admins carry a tenant context
        // that must not hide — or be confused with — the session's tenant). GetWithRolesAsync also loads
        // Tenant so we can enforce tenant deactivation/suspension right at approval time.
        var approver = await _adminRepository.GetWithRolesAsync(approverId.Value, ct);
        if (approver is null || approver.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["qrLogin.approverUnavailable"]);

        if (approver.Tenant is { IsActive: false })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);

        if (approver.Tenant?.IsSuspended == true)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        if (!approver.IsActive || !approver.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (approver.LockoutEnd.HasValue && approver.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, approver.LockoutEnd)
            );
        }

        // Never cross-tenant: tenant admin ⇄ own tenant's sessions only; platform admin ⇄ platform sessions only.
        if (session.TenantId != approver.TenantId)
        {
            _logger.LogWarning(
                "QR session {SessionId} approval refused: session tenant {SessionTenant} != approver tenant {ApproverTenant}",
                session.Id,
                session.TenantId,
                approver.TenantId
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["qrLogin.tenantMismatch"]);
        }

        // Atomic decision: only one approve/reject/expiry wins.
        var approved = await _sessionRepository.TryApproveAsync(session.Id, approverId.Value, ct);
        if (!approved)
        {
            return Result.Failure<QrApprovalConfirmation>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["qrLogin.invalidState"])
            );
        }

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
