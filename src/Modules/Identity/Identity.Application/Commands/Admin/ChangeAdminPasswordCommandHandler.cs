using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for ChangeAdminPasswordCommand
/// </summary>
public sealed class ChangeAdminPasswordCommandHandler
    : IRequestHandler<ChangeAdminPasswordCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ChangeAdminPasswordCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly INotificationService? _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeAdminPasswordCommandHandler"/> class.
    /// </summary>
    public ChangeAdminPasswordCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IEmailSender emailSender,
        ILogger<ChangeAdminPasswordCommandHandler> logger,
        ILocalizer localizer,
        ICurrentUser currentUser,
        INotificationService? notificationService = null
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _emailSender = emailSender;
        _logger = logger;
        _l = localizer;
        _currentUser = currentUser;
        _auditHubSubscriptions = auditHubSubscriptions;
        _notificationService = notificationService;
    }

    /// <summary>
    /// Handles the change admin password operation.
    /// </summary>
    public async Task<Result> Handle(ChangeAdminPasswordCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        // SECURITY: this endpoint is "change YOUR OWN password" (see the doc comment above and
        // AdminsController's ChangePassword action) — a separate, permission-gated action
        // (ResetPassword, admins.reset_password) exists for an admin resetting someone else's
        // password. Without this check, the {id} route parameter was trusted outright: any
        // authenticated admin could target another admin's id here. The CurrentPassword+2FA
        // checks below narrow the practical blast radius (the caller still needs the target's
        // real current password/2FA code), but the endpoint must never process a mismatched id
        // at all — self-service password change has no reason to accept one.
        if (id != _currentUser.Id)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["admin.canOnlyChangeOwnPassword"]);
        }

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            var adminTenantIds = admin
                .AdminRoles.Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.GetValueOrDefault())
                .ToList();

            if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (
                adminTenantIds.Count > 0
                && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        // Verify current password
        if (!_passwordHasher.Verify(request.CurrentPassword, admin.PasswordHash))
        {
            return Error.Validation(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        // If 2FA is enabled, require a valid code
        if (admin.IsTwoFactorEnabled)
        {
            if (string.IsNullOrEmpty(request.TwoFactorCode))
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorCodeRequired,
                    _l["twoFactor.codeRequired"]
                );
            }

            if (
                string.IsNullOrEmpty(admin.TwoFactorSecret)
                || !_tfaService.VerifyCode(admin.TwoFactorSecret, request.TwoFactorCode)
            )
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorInvalidCode,
                    _l["twoFactor.invalidCode"]
                );
            }
        }

        admin.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        admin.PasswordLastChanged = DateTime.UtcNow;
        admin.MustChangePassword = false; // Clear forced change flag

        // OWASP ASVS V3.3.3: Invalidate ALL active sessions on password change.
        // If an attacker stole a refresh token before the password change,
        // revoking all sessions ensures they lose access immediately.
        await _refreshTokenRepository.RevokeAllForAdminAsync(
            admin.Id,
            "Password changed — all sessions revoked (OWASP V3.3.3)",
            ct
        );
        _logger.LogInformation(
            "All sessions revoked for admin {AdminId} after password change",
            id
        );

        // GetWithRolesAsync's projection is .AsNoTracking() — the mutations above are on a
        // detached instance EF isn't watching. Without this, SaveChangesAsync silently no-ops.
        //
        // Tenant/AdminRoles were only needed for the scope/policy checks above — DbSet.Update()
        // walks the full entity graph and tries to re-attach them, but they're already tracked
        // elsewhere in this DbContext scope (confirmed live: caused ENTITY_OPERATION_CONFLICT
        // on Tenant). Clear them first so only the Admin row itself gets attached.
        admin.Tenant = null;
        admin.AdminRoles = [];
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);
        _auditHubSubscriptions.RequestAdminRevocation(admin.Id);

        // Revoking the refresh token alone doesn't touch any access token this admin's other
        // devices already hold — it would otherwise stay valid for its full remaining lifetime.
        // Mark the account so the next request with that token is rejected outright, mirroring
        // AdminResetPasswordWithOtpCommandHandler / ResetPasswordWithOtpCommandHandler.
        await _revocationCache.MarkRevokedAsync(admin.Id, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordChanged,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = id, Username = admin.Username }
            ),
            ct
        );

        // Notify the admin their own password changed. A failed notification must never fail
        // the password change itself — same non-blocking try/catch used across this codebase's
        // other password-change paths.
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    admin.Email,
                    "PasswordChanged",
                    new Dictionary<string, string>
                    {
                        { "UserName", admin.FirstName ?? admin.Username },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send admin password-changed notification email");
        }

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Administrative Password Rotated",
                    "Your enterprise administrative password was changed and all prior sessions were revoked.",
                    Core.Domain.Enums.NotificationType.Warning,
                    Core.Domain.Enums.NotificationTarget.User,
                    userId: admin.Id,
                    tenantId: _currentUser.TenantId,
                    category: Core.Domain.Enums.NotificationCategory.Security,
                    actionUrl: "/account/security",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(
                    ex,
                    "Post-commit password rotation notification failed for admin {AdminId}.",
                    admin.Id
                );
            }
        }

        return Result.Success();
    }
}
