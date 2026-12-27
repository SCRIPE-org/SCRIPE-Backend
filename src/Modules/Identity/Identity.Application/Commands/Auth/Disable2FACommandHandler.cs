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
using DomainUser = global::Identity.Domain.Entities.User;
using TenantEntity = global::Identity.Domain.Entities.Tenant;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for disabling operator 2FA.
/// Requires current password, serialized TOTP (with replay protection) or backup code,
/// enforces mandatory tenant/edition MFA policy, and revokes existing sessions.
/// </summary>
public sealed partial class Disable2FACommandHandler
    : IRequestHandler<Disable2FACommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly ILogger<Disable2FACommandHandler>? _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IUserPasskeyRepository? _passkeyRepository;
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
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        ILogger<Disable2FACommandHandler>? logger = null,
        ICurrentUser? currentUser = null,
        ISecurityPolicyService? securityPolicyService = null,
        IUserPasskeyRepository? passkeyRepository = null,
        IRefreshTokenRepository? refreshTokenRepository = null,
        IAccountRevocationCache? revocationCache = null,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ISudoService? sudoService = null
    )
    {
        _userRepository = userRepository;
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

        // PWD-07: Self-service 2FA disablement is strictly scoped to the authenticated user themselves.
        // Delegated user MFA resets must go through the Sudo-gated ResetUserMfaCommand flow.
        if (_currentUser.Id.Value != request.UserId)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        var userWithRoles = await _userRepository.GetWithRolesAsync(request.UserId, ct);
        if (userWithRoles is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var policyTenantId =
            userWithRoles.TenantId
            ?? userWithRoles.UserRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "user",
            request.UserId,
            _distributedLock,
            ct
        );

        var user = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(request.UserId, ct);
        if (user == null || user.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        if (!HasSelfTenantAccess(user, userWithRoles))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var healthError = ValidateUserAndTenantHealth(user, userWithRoles.Tenant);
        if (healthError is not null)
            return healthError;

        policyTenantId ??= user.TenantId;
        var hasLocalPassword = !string.IsNullOrEmpty(user.PasswordHash);
        if (
            hasLocalPassword
            && (
                string.IsNullOrEmpty(request.Password)
                || !_passwordHasher.Verify(request.Password, user.PasswordHash!)
            )
        )
        {
            await AccountLockoutRecordingHelper.RecordUserFailureAsync(
                user,
                policyTenantId,
                "Invalid password during 2FA disable",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                ct: ct
            );
            return Error.Unauthorized(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        if (!user.IsTwoFactorEnabled)
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);

        var hasPasskey =
            _passkeyRepository is not null
            && (await _passkeyRepository.GetByUserIdAsync(user.Id, ct)).Any(p => !p.IsDeleted);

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

            var sudo = await _sudoService.ValidateCurrentSessionElevationAsync(user.Id, null, ct);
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
            var totpStatus = await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                user,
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
                && user.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
            )
                usedBackupCode = true;
            else if (totpStatus != TotpVerificationStatus.Valid)
            {
                await AccountLockoutRecordingHelper.RecordUserFailureAsync(
                    user,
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

        user.DisableTwoFactor();
        user.ResetFailedAttempts();
        _userRepository.Update(user);

        if (_refreshTokenRepository is not null)
            await _refreshTokenRepository.RevokeAllForUserAsync(
                user.Id,
                "2FA disabled — sessions revoked",
                ct
            );

        await _unitOfWork.SaveChangesAsync(ct);

        if (_sudoService is not null)
            await _sudoService.LockAsync(user.Id, ct);

        _auditHubSubscriptions?.RequestUserRevocation(user.Id);
        if (_revocationCache is not null)
            await _revocationCache.MarkRevokedAsync(user.Id, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorDisabled,
            JsonSerializer.Serialize(
                new
                {
                    UserId = user.Id,
                    Username = user.Username,
                    UsedBackupCode = usedBackupCode,
                }
            ),
            ct
        );

        await NotifyDisablementAsync(user.Id, policyTenantId, ct);
        return true;
    }
}
