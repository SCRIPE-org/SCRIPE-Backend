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
    private readonly IUserRepository _adminRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IAdminPasskeyRepository? _adminPasskeyRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcIdentityQueryHandler"/>.
    /// </summary>
    /// <param name="refreshTokenRepository">Repository for looking up OIDC refresh tokens.</param>
    /// <param name="adminRepository">Repository for querying administrator accounts and workspace memberships.</param>
    /// <param name="customerAccountRepository">Repository for retrieving user account details.</param>
    /// <param name="tenantRepository">Repository for verifying owning tenant active and suspension state.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    /// <param name="securityPolicyService">Optional security policy service to enforce mandatory 2FA enrollment walls.</param>
    /// <param name="adminPasskeyRepository">Optional passkey repository used to verify MFA enrollment.</param>
    public GetOidcIdentityQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IUserRepository adminRepository,
        ICustomerAccountRepository customerAccountRepository,
        ITenantRepository tenantRepository,
        ILocalizer localizer,
        ISecurityPolicyService? securityPolicyService = null,
        IAdminPasskeyRepository? adminPasskeyRepository = null
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _customerAccountRepository = customerAccountRepository;
        _tenantRepository = tenantRepository;
        _l = localizer;
        _securityPolicyService = securityPolicyService;
        _adminPasskeyRepository = adminPasskeyRepository;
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
            var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(
                refreshToken.UserId.Value,
                cancellationToken
            );
            if (admin == null || admin.IsDeleted || !admin.IsActive || !admin.IsAccountActivated)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"] ?? "Admin user not found or inactive"
                );
            }

            if (admin.LockoutEnd.HasValue && admin.LockoutEnd > now)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
                );
            }

            if (admin.MustChangePassword)
            {
                return Error.Forbidden(
                    ErrorCodes.MustChangePassword,
                    "Password change required before establishing an OIDC session."
                );
            }

            if (!admin.IsTwoFactorEnabled && _securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    admin.TenantId,
                    cancellationToken
                );
                if (policy.Mfa.Require2FA)
                {
                    var hasPasskey =
                        _adminPasskeyRepository is not null
                        && (
                            await _adminPasskeyRepository.GetByAdminIdAsync(
                                admin.Id,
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

            if (admin.TenantId.HasValue)
            {
                if (
                    (
                        admin.Tenant is not null
                        && (
                            admin.Tenant.IsSuspended
                            || !admin.Tenant.IsActive
                            || admin.Tenant.IsDeleted
                        )
                    )
                    || !await _tenantRepository.IsActiveTenantAsync(
                        admin.TenantId.Value,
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
                new OidcIdentityDto(admin.Id, admin.Username, true, admin.TenantId)
            );
        }
        else if (refreshToken.CustomerAccountId.HasValue)
        {
            var user = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
                refreshToken.CustomerAccountId.Value,
                cancellationToken
            );
            if (user == null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"] ?? "User not found or inactive"
                );
            }

            if (user.LockoutEnd.HasValue && user.LockoutEnd > now)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                );
            }

            if (user.MustChangePassword)
            {
                return Error.Forbidden(
                    ErrorCodes.MustChangePassword,
                    "Password change required before establishing an OIDC session."
                );
            }

            if (!user.IsTwoFactorEnabled && _securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    user.TenantId,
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
                user.TenantId == Guid.Empty
                || (
                    user.Tenant is not null
                    && (user.Tenant.IsSuspended || !user.Tenant.IsActive || user.Tenant.IsDeleted)
                )
                || !await _tenantRepository.IsActiveTenantAsync(user.TenantId, cancellationToken)
            )
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantSuspended"] ?? "Tenant is suspended or inactive"
                );
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(user.Id, user.Username, false, user.TenantId)
            );
        }

        return Error.Problem(
            _l["auth.invalidRefreshToken"] ?? "Invalid refresh token user association"
        );
    }
}
