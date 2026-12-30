using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Authoritative session-issuer rotation bridge for <see cref="RefreshTokenCommandHandler"/>.
/// </summary>
public sealed partial class RefreshTokenCommandHandler
{
    private async Task<Result<TokenResponse>> RotateViaSessionIssuerAsync(
        RefreshToken token,
        RefreshTokenCommand request,
        CancellationToken ct
    )
    {
        if (token.UserId.HasValue)
        {
            var operationalUser = await _userRepository.GetWithRolesAsync(token.UserId.Value, ct);
            if (operationalUser is null)
                return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));

            var targetHealth = ValidateUserSessionEligibility(operationalUser);
            if (targetHealth.IsFailure)
                return targetHealth.Error;

            if (_authOriginPolicyEvaluator is not null)
            {
                var originError = await _authOriginPolicyEvaluator.ValidateRefreshOriginAsync(
                    request.RequestOrigin,
                    operationalUser.TenantId,
                    operationalUser.Tenant?.Code,
                    isOperationalUser: true,
                    ct
                );
                if (originError is not null)
                    return originError;
            }

            if (token.ImpersonatorUserId.HasValue)
            {
                var impersonator = await _userRepository.GetWithRolesAsync(
                    token.ImpersonatorUserId.Value,
                    ct
                );
                if (impersonator is null)
                    return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

                var impersonatorHealth = ValidateUserSessionEligibility(impersonator);
                if (impersonatorHealth.IsFailure)
                    return impersonatorHealth.Error;
            }

            var session = await _sessionIssuerService!.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: operationalUser,
                    PreloadedUserWithRoles: operationalUser,
                    StaySignedIn: token.StaySignedIn,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    ReplaceRefreshToken: token,
                    ReplaceReason: "Replaced by new token",
                    EnforceMfaChallenge: false,
                    ImpersonatorUserId: token.ImpersonatorUserId,
                    CheckPasswordExpiry: !token.ImpersonatorUserId.HasValue,
                    EnforceConcurrentSessionLimit: false,
                    CommitUnitOfWork: true
                ),
                ct
            );
            if (session.IsFailure)
            {
                return await ReconcileSessionIssuerFailureAsync(
                    session.Error,
                    request.RefreshToken,
                    ct
                );
            }

            var response = session.Value.Tokens;
            if (response.UserProfile is not null && session.Value.UserTokenData is { } tokenData)
            {
                var restrictedFields =
                    tokenData.RestrictedFields.Count > 0 ? tokenData.RestrictedFields : null;
                response = response with
                {
                    UserProfile = response.UserProfile with
                    {
                        Permissions = tokenData.Permissions,
                        RestrictedFields =
                            restrictedFields != null && restrictedFields.Count > 0
                                ? new Dictionary<string, List<string>>(restrictedFields)
                                : response.UserProfile.RestrictedFields,
                    },
                };
            }

            return response;
        }

        if (token.CustomerAccountId.HasValue)
        {
            var customerAccountResult = await LoadEligibleCustomerAccountAsync(
                token.CustomerAccountId.Value,
                ct
            );
            if (customerAccountResult.IsFailure)
                return customerAccountResult.Error;

            if (_authOriginPolicyEvaluator is not null)
            {
                var originError = await _authOriginPolicyEvaluator.ValidateRefreshOriginAsync(
                    request.RequestOrigin,
                    customerAccountResult.Value.TenantId,
                    customerAccountResult.Value.Tenant?.Code,
                    isOperationalUser: false,
                    ct
                );
                if (originError is not null)
                    return originError;
            }

            var session = await _sessionIssuerService!.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: customerAccountResult.Value,
                    StaySignedIn: token.StaySignedIn,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    ReplaceRefreshToken: token,
                    ReplaceReason: "Replaced by new token",
                    EnforceMfaChallenge: false,
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: false,
                    CommitUnitOfWork: true
                ),
                ct
            );
            if (session.IsFailure)
            {
                return await ReconcileSessionIssuerFailureAsync(
                    session.Error,
                    request.RefreshToken,
                    ct
                );
            }

            return session.Value.Tokens;
        }

        return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
    }

    private async Task<Error> ReconcileSessionIssuerFailureAsync(
        Error error,
        string rawRefreshToken,
        CancellationToken ct
    )
    {
        if (error.Code != ErrorCodes.SessionRevoked)
        {
            return error;
        }

        return await ReconcileCasFailureErrorAsync(rawRefreshToken, error, ct);
    }

    private async Task<Error> ReconcileCasFailureErrorAsync(
        string rawRefreshToken,
        Error fallbackError,
        CancellationToken ct
    )
    {
        // Re-read the authoritative row: a failed CAS also means the token may simply have
        // expired between the initial check and the conditional update. Only a token already
        // replaced by a successful rotation triggers family-wide reuse revocation.
        var latestToken = await _refreshTokenRepository.GetByTokenAsync(rawRefreshToken, ct);
        if (latestToken?.ReplacedByToken != null)
        {
            await RevokeAccountSessionsAsync(latestToken, ct);
            return fallbackError;
        }

        if (
            latestToken is not null
            && !latestToken.RevokedAt.HasValue
            && (
                latestToken.ExpiresAt <= DateTime.UtcNow
                || (
                    latestToken.AbsoluteExpiresAt.HasValue
                    && latestToken.AbsoluteExpiresAt.Value <= DateTime.UtcNow
                )
            )
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);
        }

        return fallbackError;
    }

    private async Task<
        Result<Identity.Domain.Entities.CustomerAccount>
    > LoadEligibleCustomerAccountAsync(Guid customerAccountId, CancellationToken ct)
    {
        var customerAccount = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
            customerAccountId,
            ct
        ) ?? await _customerAccountRepository.GetByIdAsync(customerAccountId, ct);
        if (customerAccount == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("customerAccount"));

        if (
            !customerAccount.IsActive
            || customerAccount.IsDeleted
            || !customerAccount.IsAccountActivated
        )
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                    _l,
                    customerAccount.LockoutEnd
                )
            );
        }

        if (customerAccount.Tenant is not null)
        {
            if (!customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantDeactivated"]
                );
            }

            if (customerAccount.Tenant.IsSuspended)
            {
                var isCanceled = customerAccount.Tenant.SuspensionType == "Canceled";
                var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
                return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
            }
        }
        else if (
            _tenantRepository is not null
            && !await _tenantRepository.IsActiveTenantAsync(customerAccount.TenantId, ct)
        )
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        return customerAccount;
    }
}
