using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Completes a forced first-login password change for a customer account authenticated with <c>mcp=true</c>,
/// revoking prior sessions and rotating tokens in-place (advancing to <c>mfa_enroll=true</c> if required).
/// </summary>
public sealed class ForceCustomerAccountChangePasswordCommandHandler
    : IRequestHandler<ForceCustomerAccountChangePasswordCommand, Result<TokenResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly ISessionIssuerService _sessionIssuerService;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForceCustomerAccountChangePasswordCommandHandler"/> class.
    /// </summary>
    public ForceCustomerAccountChangePasswordCommandHandler(
        ICurrentUser currentUser,
        ICustomerAccountRepository customerAccountRepository,
        IPasswordHasher passwordHasher,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordMutationService passwordMutationService,
        ISessionIssuerService sessionIssuerService,
        ILocalizer localizer,
        ISecurityPolicyService? securityPolicyService = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _currentUser = currentUser;
        _customerAccountRepository = customerAccountRepository;
        _passwordHasher = passwordHasher;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _passwordMutationService = passwordMutationService;
        _sessionIssuerService = sessionIssuerService;
        _l = localizer;
        _securityPolicyService = securityPolicyService;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Validates and commits the forced replacement password and rotates customer account tokens in-place.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ForceCustomerAccountChangePasswordCommand request,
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

        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "New password and confirmation password must match."
            );
        }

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

        if (!customerAccount.MustChangePassword)
        {
            return Error.Forbidden(
                "Identity.MustChangePasswordNotRequired",
                "Forced password change is only permitted when MustChangePassword is required."
            );
        }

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

        if (
            !string.IsNullOrEmpty(customerAccount.PasswordHash)
            && _passwordHasher.Verify(request.NewPassword, customerAccount.PasswordHash)
        )
        {
            return Error.Validation(ErrorCodes.PasswordHistoryReuse, _l["password.sameAsCurrent"]);
        }

        return await CustomerAccountPasswordRotationHelper.MutateAndRotateSessionAsync(
            customerAccount,
            request.NewPassword,
            PasswordMutationKind.ForceChange,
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
