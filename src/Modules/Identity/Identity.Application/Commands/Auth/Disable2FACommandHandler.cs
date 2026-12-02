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
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using AdminEntity = global::Identity.Domain.Entities.Admin;
using TenantEntity = global::Identity.Domain.Entities.Tenant;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for disabling administrator 2FA.
/// Requires current password, serialized TOTP (with replay protection) or backup code,
/// enforces mandatory tenant/edition MFA policy, and revokes existing sessions.
/// </summary>
public sealed class Disable2FACommandHandler : IRequestHandler<Disable2FACommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly ILogger<Disable2FACommandHandler>? _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IAdminPasskeyRepository? _passkeyRepository;
    private readonly IRefreshTokenRepository? _refreshTokenRepository;
    private readonly IAccountRevocationCache? _revocationCache;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISudoService? _sudoService;

    /// <summary>
    /// Initializes a new instance of the <see cref="Disable2FACommandHandler"/> class.
    /// </summary>
    public Disable2FACommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        ILogger<Disable2FACommandHandler>? logger = null,
        ICurrentUser? currentUser = null,
        ISecurityPolicyService? securityPolicyService = null,
        IAdminPasskeyRepository? passkeyRepository = null,
        IRefreshTokenRepository? refreshTokenRepository = null,
        IAccountRevocationCache? revocationCache = null,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ISudoService? sudoService = null
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _notificationService = notificationService;
        _logger = logger;
        _currentUser = currentUser;
        _securityPolicyService = securityPolicyService;
        _passkeyRepository = passkeyRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _sudoService = sudoService;
    }

    /// <inheritdoc />
    public async Task<Result<bool>> Handle(Disable2FACommand request, CancellationToken ct)
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        if (
            _currentUser is null
            || !_currentUser.Id.HasValue
            || _currentUser.Id.Value == Guid.Empty
        )
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        // PWD-07: Self-service 2FA disablement is strictly scoped to the authenticated admin themselves.
        // Delegated admin MFA resets must go through the Sudo-gated ResetAdminMfaCommand flow.
        if (_currentUser.Id.Value != request.AdminId)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(request.AdminId, ct);
        if (adminWithRoles is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var policyTenantId =
            adminWithRoles.TenantId
            ?? adminWithRoles.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "admin",
            request.AdminId,
            _distributedLock,
            ct
        );

        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(request.AdminId, ct);
        if (admin == null || admin.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        if (!HasSelfTenantAccess(admin, adminWithRoles))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var healthError = ValidateAdminAndTenantHealth(admin, adminWithRoles.Tenant);
        if (healthError is not null)
            return healthError;

        policyTenantId ??= admin.TenantId;
        var hasLocalPassword = !string.IsNullOrEmpty(admin.PasswordHash);
        if (
            hasLocalPassword
            && (
                string.IsNullOrEmpty(request.Password)
                || !_passwordHasher.Verify(request.Password, admin.PasswordHash!)
            )
        )
        {
            await AccountLockoutRecordingHelper.RecordAdminFailureAsync(
                admin,
                policyTenantId,
                "Invalid password during 2FA disable",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                ct: ct
            );
            return Error.Unauthorized(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        if (!admin.IsTwoFactorEnabled)
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);

        var hasPasskey =
            _passkeyRepository is not null
            && (await _passkeyRepository.GetByAdminIdAsync(admin.Id, ct)).Any(p => !p.IsDeleted);

        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(policyTenantId, ct);
            if (policy.Mfa.Require2FA && !hasPasskey)
                return Error.Forbidden(
                    ErrorCodes.MfaEnrollmentRequired,
                    _l["twoFactor.cannotDisableRequiredPolicy"]
                );
        }

        var usedBackupCode = false;
        if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
        {
            if (hasLocalPassword || !hasPasskey || _sudoService is null)
                return Error.Validation(
                    ErrorCodes.TwoFactorCodeRequired,
                    _l["twoFactor.codeRequired"]
                );

            var sudo = await _sudoService.ValidateCurrentSessionElevationAsync(admin.Id, null, ct);
            if (
                !sudo.IsValid
                || !string.Equals(sudo.MethodUsed, "passkey", StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Forbidden(
                    sudo.FailureCode ?? "Identity.SudoRequired",
                    sudo.FailureMessage ?? "Passkey Sudo elevation or TOTP code is required."
                );
            }
        }
        else
        {
            var code = request.TwoFactorCode.Trim();
            var totpStatus = await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                admin,
                code,
                _tfaService,
                _distributedCache,
                ct
            );
            if (totpStatus == TotpVerificationStatus.Replayed)
                return Error.Validation(
                    ErrorCodes.TwoFactorCodeAlreadyUsed,
                    _l["twoFactor.codeAlreadyUsed"]
                );
            if (
                totpStatus != TotpVerificationStatus.Valid
                && admin.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
            )
                usedBackupCode = true;
            else if (totpStatus != TotpVerificationStatus.Valid)
            {
                await AccountLockoutRecordingHelper.RecordAdminFailureAsync(
                    admin,
                    policyTenantId,
                    "Invalid 2FA code during 2FA disable",
                    _securityPolicyService,
                    _unitOfWork,
                    _auditService,
                    ct: ct
                );
                return Error.Unauthorized(
                    ErrorCodes.TwoFactorInvalidCode,
                    _l["twoFactor.invalidCode"]
                );
            }
        }

        admin.DisableTwoFactor();
        admin.ResetFailedAttempts();
        _adminRepository.Update(admin);

        if (_refreshTokenRepository is not null)
            await _refreshTokenRepository.RevokeAllForAdminAsync(
                admin.Id,
                "2FA disabled — sessions revoked",
                ct
            );

        await _unitOfWork.SaveChangesAsync(ct);

        if (_sudoService is not null)
            await _sudoService.LockAsync(admin.Id, ct);

        _auditHubSubscriptions?.RequestAdminRevocation(admin.Id);
        if (_revocationCache is not null)
            await _revocationCache.MarkRevokedAsync(admin.Id, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorDisabled,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    Username = admin.Username,
                    UsedBackupCode = usedBackupCode,
                }
            ),
            ct
        );

        await NotifyDisablementAsync(admin.Id, policyTenantId, ct);
        return true;
    }

    private bool HasSelfTenantAccess(AdminEntity admin, AdminEntity adminWithRoles)
    {
        if (_currentUser?.TenantId is not { } currentTenantId || currentTenantId == Guid.Empty)
            return true;

        if (admin.TenantId.HasValue)
            return admin.TenantId.Value == currentTenantId;

        return adminWithRoles.AdminRoles.Any(ar =>
            !ar.TenantId.HasValue || ar.TenantId == currentTenantId
        );
    }

    private Error? ValidateAdminAndTenantHealth(AdminEntity admin, TenantEntity? rolesTenant)
    {
        if (!admin.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        if (!admin.IsAccountActivated)
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                _l["auth.accountNotActivated"]
            );

        var tenant = admin.Tenant ?? rolesTenant;
        if (tenant is { IsActive: false } or { IsDeleted: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        if (tenant is { IsSuspended: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        return null;
    }

    private async Task NotifyDisablementAsync(Guid adminId, Guid? tenantId, CancellationToken ct)
    {
        if (_notificationService is null)
            return;
        try
        {
            await _notificationService.SendAsync(
                "Two-Factor Authentication (2FA) Disabled",
                "TOTP Multi-Factor Authentication was disabled on your enterprise account.",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: adminId,
                tenantId: tenantId,
                category: NotificationCategory.Security,
                actionUrl: "/account/security",
                ct: ct
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(
                ex,
                "Post-commit 2FA disablement notification failed for admin {AdminId}.",
                adminId
            );
        }
    }
}
