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
/// Executes the business operations for processing the <see cref="ConfirmCustomerAccount2FACommand"/> command.
/// Enforces feature gates, account lockout/replay/time-step guards, per-account concurrency locking,
/// and security audit logging aligned with <see cref="Confirm2FACommandHandler"/>.
/// </summary>
public sealed class ConfirmCustomerAccount2FACommandHandler
    : IRequestHandler<ConfirmCustomerAccount2FACommand, Result<bool>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly SecurityOptions _securityOptions;
    private readonly IFeatureChecker? _featureChecker;
    private readonly ICurrentUser? _currentUser;
    private readonly IAuditService? _auditService;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmCustomerAccount2FACommandHandler"/> class.
    /// </summary>
    public ConfirmCustomerAccount2FACommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        IOptions<SecurityOptions>? securityOptions = null,
        IFeatureChecker? featureChecker = null,
        ICurrentUser? currentUser = null,
        IAuditService? auditService = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _securityOptions = securityOptions?.Value ?? new SecurityOptions();
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _auditService = auditService;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _securityPolicyService = securityPolicyService;
    }

    /// <summary>
    /// Confirms two-factor authentication enrollment for a customer account.
    /// </summary>
    public async Task<Result<bool>> Handle(
        ConfirmCustomerAccount2FACommand request,
        CancellationToken ct
    )
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Result.Failure<bool>(
                Error.Forbidden(
                    ErrorCodes.ImpersonationWriteForbidden,
                    _l["auth.impersonationWriteForbidden"]
                )
            );
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "customer_account",
            request.CustomerAccountId,
            _distributedLock,
            ct
        );

        var customerAccount = await _customerAccountRepository.GetByIdAsync(request.CustomerAccountId, ct);
        if (customerAccount == null || customerAccount.IsDeleted || !customerAccount.IsActive)
        {
            return Result.Failure<bool>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        if (
            _currentUser?.IsAuthenticated == true
            && _currentUser.Id is Guid callerId
            && callerId != Guid.Empty
            && callerId != customerAccount.Id
            && (
                !_currentUser.IsOperationalUser
                || (
                    _currentUser.TenantId is Guid callerTenantId
                    && callerTenantId != Guid.Empty
                    && callerTenantId != customerAccount.TenantId
                )
            )
        )
        {
            return Result.Failure<bool>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"))
            );
        }

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Result.Failure<bool>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
                )
            );
        }

        if (
            customerAccount.TenantId != Guid.Empty
            && _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(customerAccount.TenantId, "Identity.2FA.Enabled", ct)
        )
        {
            return Result.Failure<bool>(
                Error.Forbidden("Entitlements.FeatureDisabled", _l["feature.notAvailable"])
            );
        }

        if (customerAccount.IsTwoFactorEnabled)
        {
            return Result.Failure<bool>(
                Error.Conflict(ErrorCodes.TwoFactorAlreadyEnabled, _l["twoFactor.alreadyEnabled"])
            );
        }

        if (string.IsNullOrEmpty(customerAccount.TwoFactorSecret))
        {
            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorNotInitiated, _l["twoFactor.notInitiated"])
            );
        }

        var totpStatus = await TotpVerificationGuard.VerifyAndTrackCustomerAccountTotpAsync(
            customerAccount,
            request.Code,
            _tfaService,
            _distributedCache,
            ct,
            requireEnabled: false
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

        if (totpStatus != TotpVerificationStatus.Valid)
        {
            _customerAccountRepository.Update(customerAccount);
            await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                customerAccount,
                "Invalid TOTP code during customer account 2FA confirmation",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                _securityOptions.MaxFailedAttempts,
                _securityOptions.LockoutMinutes,
                ct
            );

            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
            );
        }

        customerAccount.IsTwoFactorEnabled = true;
        customerAccount.ResetFailedAttempts();

        _customerAccountRepository.Update(customerAccount);
        await _unitOfWork.SaveChangesAsync(ct);

        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.TwoFactorEnabled,
                JsonSerializer.Serialize(
                    new
                    {
                        CustomerAccountId = customerAccount.Id,
                        Username = customerAccount.Username,
                        Stage = "Confirmed",
                    }
                ),
                ct
            );
        }

        return true;
    }
}
