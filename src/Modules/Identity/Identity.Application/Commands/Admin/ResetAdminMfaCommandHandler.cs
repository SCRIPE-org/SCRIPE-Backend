using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handles administrator-initiated MFA recovery resets (<c>PWD-07</c>): enforces data scope,
/// protected-account barrier, privilege ceiling, disables TOTP/backup codes (and optionally
/// passkeys), forces MFA re-enrollment on next login, revokes all sessions/Sudo/SignalR caches,
/// logs an audit event, and notifies the affected administrator via email.
/// </summary>
public sealed class ResetAdminMfaCommandHandler : IRequestHandler<ResetAdminMfaCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ResetAdminMfaCommandHandler> _logger;
    private readonly IAdminPasskeyRepository? _passkeyRepository;
    private readonly ISudoService? _sudoService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetAdminMfaCommandHandler"/> class.
    /// </summary>
    public ResetAdminMfaCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IAdminSecurityService adminSecurityService,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<ResetAdminMfaCommandHandler> logger,
        IAdminPasskeyRepository? passkeyRepository = null,
        ISudoService? sudoService = null
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _adminSecurityService = adminSecurityService;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
        _passkeyRepository = passkeyRepository;
        _sudoService = sudoService;
    }

    /// <inheritdoc />
    public async Task<Result> Handle(ResetAdminMfaCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var targetAdminId = idDecrypted.Value;

        if (_currentUser.Id is null || _currentUser.Id == Guid.Empty)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        if (_currentUser.Id == targetAdminId)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Use self-service 2FA management for your own account."
            );
        }

        var targetWithRoles = await _adminRepository.GetWithRolesAsync(targetAdminId, ct);
        if (targetWithRoles is null || targetWithRoles.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        if (!AdminMutationScopeGuard.CanMutateAccount(targetWithRoles, accessibleTenantIds))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.IsSuperAdmin
            && !_currentUser.HasPermissionForTenant("admins.update", targetWithRoles.TenantId)
            && !_currentUser.HasPermission("admins.update")
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var guardError = await AdminPrivilegeGuard.ValidateAdminControlActionAsync(
            _currentUser,
            _adminSecurityService,
            _dataScopeService,
            _auditService,
            targetWithRoles,
            "admins.update",
            _l,
            ct
        );
        if (guardError is not null)
            return guardError;

        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(targetAdminId, ct);
        if (admin is null || admin.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var revokedPasskeyCount = 0;
        if (request.RevokePasskeys && _passkeyRepository is not null)
        {
            var passkeys = await _passkeyRepository.GetByAdminIdAsync(admin.Id, ct);
            var now = DateTime.UtcNow;
            foreach (var passkey in passkeys.Where(p => !p.IsDeleted))
            {
                passkey.IsDeleted = true;
                passkey.DeletedAt = now;
                _passkeyRepository.Update(passkey);
                revokedPasskeyCount++;
            }
        }

        admin.DisableTwoFactor();
        admin.RequireMfaReEnrollment = true;
        _adminRepository.Update(admin);

        await _refreshTokenRepository.RevokeAllForAdminAsync(
            admin.Id,
            "MFA reset by administrator",
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        if (_sudoService is not null)
            await _sudoService.LockAsync(admin.Id, ct);

        _auditHubSubscriptions.RequestAdminRevocation(admin.Id);
        await _revocationCache.MarkRevokedAsync(admin.Id, ct);

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorResetByAdmin,
            JsonSerializer.Serialize(
                new
                {
                    TargetAdminId = admin.Id,
                    TargetTenantId = admin.TenantId,
                    ActorAdminId = _currentUser.Id,
                    RevokePasskeys = request.RevokePasskeys,
                    RevokedPasskeyCount = revokedPasskeyCount,
                    Reason = normalizedReason,
                }
            ),
            ct
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Security)
                .SendEmailAsync(
                    admin.Email,
                    "Your SCRIPE Two-Factor Authentication was reset by an administrator",
                    "<p>An administrator has reset your Two-Factor Authentication settings. All active sessions have been revoked, and you will be required to configure a new MFA factor upon your next sign-in.</p>",
                    ct
                );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed to dispatch security notification email after MFA reset for admin {AdminId}.",
                admin.Id
            );
        }

        return Result.Success();
    }
}
