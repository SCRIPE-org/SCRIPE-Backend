using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Options;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Hardened handler for <see cref="DisableCustomerAccount2FACommand"/>: requires current password plus serialized
/// TOTP (with replay defense) or backup code when self-disabling, enforces mandatory tenant/edition
/// MFA policy, logs security audit events, and revokes active user sessions (<c>MED-05</c>).
/// </summary>
public sealed class DisableCustomerAccount2FACommandHandler
    : IRequestHandler<DisableCustomerAccount2FACommand, Result<bool>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly SecurityOptions _securityOptions;
    private readonly ITfaService? _tfaService;
    private readonly IAuditService? _auditService;
    private readonly IRefreshTokenRepository? _refreshTokenRepository;
    private readonly IAccountRevocationCache? _revocationCache;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="DisableCustomerAccount2FACommandHandler"/> class.
    /// </summary>
    public DisableCustomerAccount2FACommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        IOptions<SecurityOptions>? securityOptions = null,
        ITfaService? tfaService = null,
        IAuditService? auditService = null,
        IRefreshTokenRepository? refreshTokenRepository = null,
        IAccountRevocationCache? revocationCache = null,
        ISecurityPolicyService? securityPolicyService = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ = dataScopeService;
        _l = localizer;
        _securityOptions = securityOptions?.Value ?? new SecurityOptions();
        _tfaService = tfaService;
        _auditService = auditService;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _securityPolicyService = securityPolicyService;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
    }

    /// <inheritdoc />
    public async Task<Result<bool>> Handle(
        DisableCustomerAccount2FACommand request,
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

        if (
            !_currentUser.Id.HasValue
            || _currentUser.Id.Value == Guid.Empty
            || request.CustomerAccountId != _currentUser.Id.Value
        )
            return Result.Failure<bool>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );

        if (_tfaService is null)
        {
            return Result.Failure<bool>(
                Error.Problem(
                    "Identity.TfaServiceUnavailable",
                    "Two-factor verification service is unavailable."
                )
            );
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "customer_account",
            request.CustomerAccountId,
            _distributedLock,
            ct
        );

        var trackedUser = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
            request.CustomerAccountId,
            ct
        );
        var trackedFromTenantQuery = trackedUser is not null;
        var user =
            trackedUser
            ?? await _customerAccountRepository.GetByIdAsync(request.CustomerAccountId, ct);
        if (user == null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
            return Result.Failure<bool>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
            );

        if (user.Tenant is { IsActive: false } or { IsDeleted: true } or { IsSuspended: true })
            return Result.Failure<bool>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"])
            );

        if (_currentUser.TenantId.HasValue && user.TenantId != _currentUser.TenantId.Value)
            return Result.Failure<bool>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
            );

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Result.Failure<bool>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                )
            );
        }

        if (
            !string.IsNullOrEmpty(user.PasswordHash)
            && (
                string.IsNullOrEmpty(request.Password)
                || !_passwordHasher.Verify(request.Password, user.PasswordHash)
            )
        )
        {
            await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                user,
                "Invalid password during customer account 2FA disable",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                _securityOptions.MaxFailedAttempts,
                _securityOptions.LockoutMinutes,
                ct
            );
            return Result.Failure<bool>(
                Error.Unauthorized(ErrorCodes.PasswordIncorrect, _l["password.incorrect"])
            );
        }

        if (!user.IsTwoFactorEnabled)
            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"])
            );

        if (_securityPolicyService is not null)
        {
            var tenantId = user.TenantId != Guid.Empty ? user.TenantId : (Guid?)null;
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
            if (policy.Mfa.Require2FA)
            {
                return Result.Failure<bool>(
                    Error.Forbidden(
                        ErrorCodes.MfaEnrollmentRequired,
                        _l["twoFactor.cannotDisableRequiredPolicy"]
                    )
                );
            }
        }

        var code = request.TwoFactorCode?.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorCodeRequired, _l["twoFactor.codeRequired"])
            );
        }

        var usedBackupCode = false;
        var totpStatus = await TotpVerificationGuard.VerifyAndTrackCustomerAccountTotpAsync(
            user,
            code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            return Result.Failure<bool>(
                Error.Validation(
                    ErrorCodes.TwoFactorCodeAlreadyUsed,
                    _l["twoFactor.codeAlreadyUsed"]
                )
            );
        }
        else if (
            totpStatus != TotpVerificationStatus.Valid
            && user.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
        )
        {
            usedBackupCode = true;
        }
        else if (totpStatus != TotpVerificationStatus.Valid)
        {
            await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                user,
                "Invalid 2FA code during user 2FA disable",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                _securityOptions.MaxFailedAttempts,
                _securityOptions.LockoutMinutes,
                ct
            );
            return Result.Failure<bool>(
                Error.Unauthorized(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
            );
        }

        user.IsTwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        user.BackupCodesJson = null;
        user.LastTwoFactorCodeUsed = null;
        user.LastTwoFactorCodeUsedAt = null;
        user.ResetFailedAttempts();
        if (!trackedFromTenantQuery)
            _customerAccountRepository.Update(user);

        if (_refreshTokenRepository is not null)
        {
            await _refreshTokenRepository.RevokeAllForCustomerAccountAsync(
                user.Id,
                "User 2FA disabled — sessions revoked",
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);

        if (_revocationCache is not null)
            await _revocationCache.MarkRevokedAsync(user.Id, ct);

        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.TwoFactorDisabled,
                JsonSerializer.Serialize(
                    new
                    {
                        UserId = user.Id,
                        Username = user.Username,
                        ActorId = _currentUser.Id,
                        IsSelf = true,
                        UsedBackupCode = usedBackupCode,
                    }
                ),
                ct
            );
        }

        return true;
    }
}
