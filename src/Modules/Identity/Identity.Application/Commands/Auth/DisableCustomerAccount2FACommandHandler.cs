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
/// MFA policy, logs security audit events, and revokes active customer account sessions (<c>MED-05</c>).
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

        var trackedCustomerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
            request.CustomerAccountId,
            ct
        );
        var trackedFromTenantQuery = trackedCustomerAccount is not null;
        var customerAccount = trackedCustomerAccount
            ?? await _customerAccountRepository.GetByIdAsync(request.CustomerAccountId, ct);
        if (
            customerAccount == null
            || customerAccount.IsDeleted
            || !customerAccount.IsActive
            || !customerAccount.IsAccountActivated
        )
            return Result.Failure<bool>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
            );

        if (
            customerAccount.Tenant
            is { IsActive: false }
                or { IsDeleted: true }
                or { IsSuspended: true }
        )
            return Result.Failure<bool>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"])
            );

        if (
            _currentUser.TenantId.HasValue
            && customerAccount.TenantId != _currentUser.TenantId.Value
        )
            return Result.Failure<bool>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
            );

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Result.Failure<bool>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                        _l,
                        customerAccount.LockoutEnd
                    )
                )
            );
        }

        if (
            !string.IsNullOrEmpty(customerAccount.PasswordHash)
            && (
                string.IsNullOrEmpty(request.Password)
                || !_passwordHasher.Verify(request.Password, customerAccount.PasswordHash)
            )
        )
        {
            await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                customerAccount,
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

        if (!customerAccount.IsTwoFactorEnabled)
            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"])
            );

        if (_securityPolicyService is not null)
        {
            var tenantId =
                customerAccount.TenantId != Guid.Empty ? customerAccount.TenantId : (Guid?)null;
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
            customerAccount,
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
            && customerAccount.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
        )
        {
            usedBackupCode = true;
        }
        else if (totpStatus != TotpVerificationStatus.Valid)
        {
            await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                customerAccount,
                "Invalid 2FA code during customer account 2FA disable",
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

        customerAccount.IsTwoFactorEnabled = false;
        customerAccount.TwoFactorSecret = null;
        customerAccount.BackupCodesJson = null;
        customerAccount.LastTwoFactorCodeUsed = null;
        customerAccount.LastTwoFactorCodeUsedAt = null;
        customerAccount.ResetFailedAttempts();
        if (!trackedFromTenantQuery)
            _customerAccountRepository.Update(customerAccount);

        if (_refreshTokenRepository is not null)
        {
            await _refreshTokenRepository.RevokeAllForCustomerAccountAsync(
                customerAccount.Id,
                "Customer account 2FA disabled — sessions revoked",
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);

        if (_revocationCache is not null)
            await _revocationCache.MarkRevokedAsync(customerAccount.Id, ct);

        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.TwoFactorDisabled,
                JsonSerializer.Serialize(
                    new
                    {
                        CustomerAccountId = customerAccount.Id,
                        Username = customerAccount.Username,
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
