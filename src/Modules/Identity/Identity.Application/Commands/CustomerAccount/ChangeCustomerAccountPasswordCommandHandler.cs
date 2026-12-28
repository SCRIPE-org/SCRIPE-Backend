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

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Handles authenticated self-service password rotation for a customer account, enforcing current password,
/// optional 2FA/backup code with replay and lockout guards, and in-place session rotation.
/// </summary>
public sealed class ChangeCustomerAccountPasswordCommandHandler
    : IRequestHandler<ChangeCustomerAccountPasswordCommand, Result<TokenResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly ISessionIssuerService _sessionIssuerService;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeCustomerAccountPasswordCommandHandler"/> class.
    /// </summary>
    public ChangeCustomerAccountPasswordCommandHandler(
        ICurrentUser currentUser,
        ICustomerAccountRepository customerAccountRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordMutationService passwordMutationService,
        ISessionIssuerService sessionIssuerService,
        ISecurityPolicyService securityPolicyService,
        IAuditService auditService,
        ILocalizer localizer,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _currentUser = currentUser;
        _customerAccountRepository = customerAccountRepository;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _passwordMutationService = passwordMutationService;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _auditService = auditService;
        _l = localizer;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Validates caller credentials, rotates password atomically, revokes sibling sessions,
    /// and issues rotated <see cref="TokenResponse"/> preserving the active session.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ChangeCustomerAccountPasswordCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not { } customerAccountId || customerAccountId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        if (
            request.ConfirmPassword is not null
            && !string.Equals(
                request.NewPassword,
                request.ConfirmPassword,
                StringComparison.Ordinal
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "New password and confirmation password must match."
            );
        }

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "customer_account",
            customerAccountId,
            _distributedLock,
            ct
        );

        var customerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
            customerAccountId,
            ct
        );
        if (customerAccount is null || customerAccount.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));

        var healthError = CustomerAccountPasswordRotationHelper.ValidateCustomerAccountHealth(
            customerAccount,
            _l
        );
        if (healthError is not null)
            return healthError;

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                customerAccount.Tenant,
                customerAccount.TenantId,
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

        if (!_passwordHasher.Verify(request.CurrentPassword, customerAccount.PasswordHash))
        {
            await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                customerAccount,
                "Invalid current password on password change",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                ct: ct
            );
            return Error.Validation(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        if (customerAccount.IsTwoFactorEnabled)
        {
            var code = request.TwoFactorCode?.Trim();
            if (string.IsNullOrWhiteSpace(code))
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorCodeRequired,
                    _l["twoFactor.codeRequired"]
                );
            }

            var totpStatus = await TotpVerificationGuard.VerifyAndTrackCustomerAccountTotpAsync(
                customerAccount,
                code,
                _tfaService,
                _distributedCache,
                ct
            );
            if (totpStatus == TotpVerificationStatus.Replayed)
            {
                return Error.Validation(
                    ErrorCodes.TwoFactorCodeAlreadyUsed,
                    _l["twoFactor.codeAlreadyUsed"]
                );
            }
            else if (
                totpStatus != TotpVerificationStatus.Valid
                && !customerAccount.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
            )
            {
                await AccountLockoutRecordingHelper.RecordCustomerAccountFailureAsync(
                    customerAccount,
                    "Invalid 2FA code on password change",
                    _securityPolicyService,
                    _unitOfWork,
                    _auditService,
                    ct: ct
                );
                return Error.Validation(
                    ErrorCodes.TwoFactorInvalidCode,
                    _l["twoFactor.invalidCode"]
                );
            }
        }

        return await CustomerAccountPasswordRotationHelper.MutateAndRotateSessionAsync(
            customerAccount,
            request.NewPassword,
            PasswordMutationKind.SelfChange,
            request.RefreshToken,
            request.DeviceInfo,
            request.IpAddress,
            _passwordMutationService,
            _sessionIssuerService,
            _refreshTokenRepository,
            _unitOfWork,
            _l,
            ct
        );
    }
}
