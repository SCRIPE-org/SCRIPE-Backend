using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcIdentityQuery"/> query.
/// Validates the refresh token and verifies that the associated User or CustomerAccount is active,
/// not soft-deleted, not locked out, and belongs to an active non-suspended tenant.
/// </summary>
public sealed class GetOidcIdentityQueryHandler
    : IRequestHandler<GetOidcIdentityQuery, Result<OidcIdentityDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IUserPasskeyRepository? _userPasskeyRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcIdentityQueryHandler"/>.
    /// </summary>
    /// <param name="refreshTokenRepository">Repository for looking up OIDC refresh tokens.</param>
    /// <param name="userRepository">Repository for querying operator accounts and workspace memberships.</param>
    /// <param name="customerAccountRepository">Repository for retrieving customer account details.</param>
    /// <param name="tenantRepository">Repository for verifying owning tenant active and suspension state.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    /// <param name="securityPolicyService">Optional security policy service to enforce mandatory 2FA enrollment walls.</param>
    /// <param name="userPasskeyRepository">Optional passkey repository used to verify MFA enrollment.</param>
    public GetOidcIdentityQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IUserRepository userRepository,
        ICustomerAccountRepository customerAccountRepository,
        ITenantRepository tenantRepository,
        ILocalizer localizer,
        ISecurityPolicyService? securityPolicyService = null,
        IUserPasskeyRepository? userPasskeyRepository = null
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _userRepository = userRepository;
        _customerAccountRepository = customerAccountRepository;
        _tenantRepository = tenantRepository;
        _l = localizer;
        _securityPolicyService = securityPolicyService;
        _userPasskeyRepository = userPasskeyRepository;
    }

    /// <summary>
    /// Handles <see cref="GetOidcIdentityQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<OidcIdentityDto>> Handle(
        GetOidcIdentityQuery request,
        CancellationToken cancellationToken
    )
    {
        var refreshToken = await _refreshTokenRepository.GetByTokenAsync(
            request.RefreshToken,
            cancellationToken
        );

        if (refreshToken == null || !refreshToken.IsActive)
        {
            return Error.Problem(_l["auth.invalidRefreshToken"] ?? "Invalid refresh token");
        }

        if (refreshToken.ImpersonatorUserId.HasValue)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
                    ?? "Impersonated sessions cannot be exchanged for OIDC identity sessions."
            );
        }

        var now = DateTime.UtcNow;

        if (refreshToken.UserId.HasValue)
        {
            var operationalUser = await _userRepository.GetByIdIgnoreFiltersAsync(
                refreshToken.UserId.Value,
                cancellationToken
            );
            if (operationalUser == null || operationalUser.IsDeleted || !operationalUser.IsActive || !operationalUser.IsAccountActivated)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"] ?? "Operational user not found or inactive"
                );
            }

            if (operationalUser.LockoutEnd.HasValue && operationalUser.LockoutEnd > now)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, operationalUser.LockoutEnd)
                );
            }

            if (operationalUser.MustChangePassword)
            {
                return Error.Forbidden(
                    ErrorCodes.MustChangePassword,
                    "Password change required before establishing an OIDC session."
                );
            }

            if (!operationalUser.IsTwoFactorEnabled && _securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    operationalUser.TenantId,
                    cancellationToken
                );
                if (policy.Mfa.Require2FA)
                {
                    var hasPasskey =
                        _userPasskeyRepository is not null
                        && (
                            await _userPasskeyRepository.GetByUserIdAsync(
                                operationalUser.Id,
                                cancellationToken
                            )
                        ).Any(p => !p.IsDeleted);
                    if (!hasPasskey)
                    {
                        return Error.Forbidden(
                            ErrorCodes.MfaEnrollmentRequired,
                            _l["auth.mfaEnrollmentRequired"]
                                ?? "Multi-factor authentication enrollment is required before establishing an OIDC session."
                        );
                    }
                }
            }

            if (operationalUser.TenantId.HasValue)
            {
                if (
                    (
                        operationalUser.Tenant is not null
                        && (
                            operationalUser.Tenant.IsSuspended
                            || !operationalUser.Tenant.IsActive
                            || operationalUser.Tenant.IsDeleted
                        )
                    )
                    || !await _tenantRepository.IsActiveTenantAsync(
                        operationalUser.TenantId.Value,
                        cancellationToken
                    )
                )
                {
                    return Error.Unauthorized(
                        ErrorCodes.AccountDeactivated,
                        _l["auth.tenantSuspended"] ?? "Tenant is suspended or inactive"
                    );
                }
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(operationalUser.Id, operationalUser.Username, true, operationalUser.TenantId)
            );
        }
        else if (refreshToken.CustomerAccountId.HasValue)
        {
            var customerAccount = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
                refreshToken.CustomerAccountId.Value,
                cancellationToken
            );
            if (
                customerAccount == null
                || customerAccount.IsDeleted
                || !customerAccount.IsActive
                || !customerAccount.IsAccountActivated
            )
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"] ?? "Customer account not found or inactive"
                );
            }

            if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > now)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
                );
            }

            if (customerAccount.MustChangePassword)
            {
                return Error.Forbidden(
                    ErrorCodes.MustChangePassword,
                    "Password change required before establishing an OIDC session."
                );
            }

            if (!customerAccount.IsTwoFactorEnabled && _securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    customerAccount.TenantId,
                    cancellationToken
                );
                if (policy.Mfa.Require2FA)
                {
                    return Error.Forbidden(
                        ErrorCodes.MfaEnrollmentRequired,
                        _l["auth.mfaEnrollmentRequired"]
                            ?? "Multi-factor authentication enrollment is required before establishing an OIDC session."
                    );
                }
            }

            if (
                customerAccount.TenantId == Guid.Empty
                || (
                    customerAccount.Tenant is not null
                    && (
                        customerAccount.Tenant.IsSuspended
                        || !customerAccount.Tenant.IsActive
                        || customerAccount.Tenant.IsDeleted
                    )
                )
                || !await _tenantRepository.IsActiveTenantAsync(customerAccount.TenantId, cancellationToken)
            )
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantSuspended"] ?? "Tenant is suspended or inactive"
                );
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(customerAccount.Id, customerAccount.Username, false, customerAccount.TenantId)
            );
        }

        return Error.Problem(
            _l["auth.invalidRefreshToken"] ?? "Invalid refresh token account association"
        );
    }
}
