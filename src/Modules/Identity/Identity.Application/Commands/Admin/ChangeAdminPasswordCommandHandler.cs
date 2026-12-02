using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handles <see cref="ChangeAdminPasswordCommand"/>: enforces non-impersonation, data scope,
/// current password + serialized TOTP/backup-code verification with lockout tracking, authoritative
/// password policy/history mutation, sibling session revocation, and in-place session rotation.
/// </summary>
public sealed partial class ChangeAdminPasswordCommandHandler
    : IRequestHandler<ChangeAdminPasswordCommand, Result<TokenResponse>>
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
    private readonly IPasswordMutationService? _passwordMutationService;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISudoService? _sudoService;
    private readonly IAdminPasskeyRepository? _passkeyRepository;
    private readonly ITenantRepository? _tenantRepository;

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
        INotificationService? notificationService = null,
        IPasswordMutationService? passwordMutationService = null,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ISudoService? sudoService = null,
        IAdminPasskeyRepository? passkeyRepository = null,
        ITenantRepository? tenantRepository = null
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
        _auditHubSubscriptions = auditHubSubscriptions;
        _emailSender = emailSender;
        _logger = logger;
        _l = localizer;
        _currentUser = currentUser;
        _notificationService = notificationService;
        _passwordMutationService = passwordMutationService;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _sudoService = sudoService;
        _passkeyRepository = passkeyRepository;
        _tenantRepository = tenantRepository;
    }

    /// <inheritdoc />
    public async Task<Result<TokenResponse>> Handle(
        ChangeAdminPasswordCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }

        var id = idDecrypted.Value;
        if (id != _currentUser.Id)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["admin.canOnlyChangeOwnPassword"]);

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(id, ct);
        if (adminWithRoles == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var scopeError = await ValidateDataScopeAsync(adminWithRoles, ct);
        if (scopeError is not null)
            return scopeError;

        var policyTenantId =
            adminWithRoles.TenantId
            ?? adminWithRoles.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "admin",
            id,
            _distributedLock,
            ct
        );

        var targetAdmin =
            await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(id, ct) ?? adminWithRoles;
        if (!ReferenceEquals(targetAdmin, adminWithRoles))
        {
            targetAdmin.Tenant ??= adminWithRoles.Tenant;
        }

        var healthError = ValidateAdminHealth(targetAdmin);
        if (healthError is not null)
            return healthError;

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                targetAdmin.Tenant,
                targetAdmin.TenantId,
                _securityPolicyService,
                _tenantRepository,
                ct
            )
        )
        {
            return Error.Forbidden(
                TenantSsoPolicyHelper.SsoRequiredErrorCode,
                "Single Sign-On (SSO) is required for this workspace. Local password changes are disabled."
            );
        }

        var hasLocalPassword = !string.IsNullOrEmpty(targetAdmin.PasswordHash);
        if (
            hasLocalPassword
            && (
                string.IsNullOrEmpty(request.CurrentPassword)
                || !_passwordHasher.Verify(request.CurrentPassword, targetAdmin.PasswordHash!)
            )
        )
        {
            await AccountLockoutRecordingHelper.RecordAdminFailureAsync(
                targetAdmin,
                policyTenantId,
                "Invalid current password on admin password change",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                ct: ct
            );
            return Error.Validation(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        var hasPasskey =
            _passkeyRepository is not null
            && (await _passkeyRepository.GetByAdminIdAsync(id, ct)).Any(p => !p.IsDeleted);

        if (targetAdmin.IsTwoFactorEnabled)
        {
            var codeError = await VerifySecondFactorAsync(
                targetAdmin,
                policyTenantId,
                request.TwoFactorCode,
                allowPasskeySudoFallback: !hasLocalPassword && hasPasskey,
                ct: ct
            );
            if (codeError is not null)
                return codeError;
        }
        else if (!hasLocalPassword && hasPasskey && _sudoService is not null)
        {
            var sudo = await _sudoService.ValidateCurrentSessionElevationAsync(id, null, ct);
            if (!sudo.IsValid)
                return Error.Forbidden(
                    sudo.FailureCode ?? "Identity.SudoRequired",
                    sudo.FailureMessage
                        ?? "Cryptographic Sudo elevation is required for initial password setup."
                );
        }

        if (_passwordMutationService is not null && _sessionIssuerService is not null)
            return await RotateWithAuthoritativeServicesAsync(
                targetAdmin,
                adminWithRoles,
                policyTenantId,
                request,
                ct
            );

        return await RotateLegacyFallbackAsync(targetAdmin, id, request.NewPassword, ct);
    }

    private Error? ValidateAdminHealth(AdminEntity admin)
    {
        if (admin.IsDeleted || !admin.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        if (!admin.IsAccountActivated)
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                _l["auth.accountNotActivated"]
            );
        if (admin.Tenant is { IsActive: false } or { IsDeleted: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        if (admin.Tenant is { IsSuspended: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        return null;
    }

    private async Task<Error?> VerifySecondFactorAsync(
        AdminEntity admin,
        Guid? policyTenantId,
        string? rawCode,
        bool allowPasskeySudoFallback,
        CancellationToken ct
    )
    {
        var code = rawCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            if (allowPasskeySudoFallback && _sudoService is not null)
            {
                var sudo = await _sudoService.ValidateCurrentSessionElevationAsync(
                    admin.Id,
                    null,
                    ct
                );
                if (
                    sudo.IsValid
                    && string.Equals(sudo.MethodUsed, "passkey", StringComparison.OrdinalIgnoreCase)
                )
                    return null;
                if (!sudo.IsValid)
                    return Error.Forbidden(
                        sudo.FailureCode ?? "Identity.SudoRequired",
                        sudo.FailureMessage ?? "Passkey Sudo elevation or TOTP code is required."
                    );
            }
            return Error.Validation(ErrorCodes.TwoFactorCodeRequired, _l["twoFactor.codeRequired"]);
        }

        var totpStatus = await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
            admin,
            code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Valid)
            return null;
        if (totpStatus == TotpVerificationStatus.Replayed)
            return Error.Validation(
                ErrorCodes.TwoFactorCodeAlreadyUsed,
                _l["twoFactor.codeAlreadyUsed"]
            );
        if (admin.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode))
            return null;

        await AccountLockoutRecordingHelper.RecordAdminFailureAsync(
            admin,
            policyTenantId,
            "Invalid 2FA code on admin password change",
            _securityPolicyService,
            _unitOfWork,
            _auditService,
            ct: ct
        );
        return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
    }
}
