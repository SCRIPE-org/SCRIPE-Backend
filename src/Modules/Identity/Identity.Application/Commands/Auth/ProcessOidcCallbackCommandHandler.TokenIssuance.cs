using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Customer account session completion for <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private async Task<Result<OidcAuthResult>> IssueCustomerAccountTokensAsync(
        Guid customerAccountId,
        OidcUserInfo userInfo,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct
    )
    {
        var customerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(customerAccountId, ct);
        if (customerAccount is null || customerAccount.IsDeleted || !customerAccount.IsActive || !customerAccount.IsAccountActivated)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        if (
            (userInfo.TenantId.HasValue && customerAccount.TenantId != userInfo.TenantId.Value)
            || (userInfo.TargetTenantId.HasValue && customerAccount.TenantId != userInfo.TargetTenantId.Value)
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
            );
        }

        if (customerAccount.Tenant is null || !customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
            );
        }

        if (customerAccount.Tenant.IsSuspended)
        {
            var locKey =
                customerAccount.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
            );
        }

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                userInfo.TenantId,
                customerAccount.TenantId,
                customerAccount.Tenant,
                _tenantRepository,
                ct,
                userInfo.ProviderName,
                _idpRepository
            )
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            await TryLogOidcCustomerAccountAttemptAsync(customerAccount.Username, false, "User locked out");
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
                )
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: customerAccount,
                    StaySignedIn: staySignedIn,
                    IpAddress: ipAddress,
                    EnforceMfaChallenge: true,
                    TrustIdpMfa: userInfo.TrustIdpMfa,
                    MfaSatisfied: userInfo.MfaSatisfied,
                    TwoFactorSource: "oidc",
                    CheckPasswordExpiry: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (issued.IsFailure)
            {
                return Result.Failure<OidcAuthResult>(issued.Error);
            }

            var tokens = issued.Value.Tokens;
            if (tokens.Requires2FA)
            {
                return new OidcAuthResult(
                    RequiresWorkspaceSelection: false,
                    Type: AccountPrincipalTypes.CustomerAccount,
                    ProviderName: userInfo.ProviderName,
                    Email: userInfo.Email,
                    Requires2FA: true,
                    TwoFactorPendingToken: tokens.TwoFactorPendingToken,
                    StaySignedIn: staySignedIn,
                    TargetTenantId: customerAccount.TenantId,
                    TargetTenantCode: customerAccount.Tenant?.Code
                );
            }

            await TryLogOidcCustomerAccountAttemptAsync(
                customerAccount.Username,
                true,
                $"OIDC ({userInfo.ProviderName})"
            );

            return new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: AccountPrincipalTypes.CustomerAccount,
                AccessToken: tokens.AccessToken,
                RefreshToken: tokens.RefreshToken,
                ExpiresAt: tokens.ExpiresAt,
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                StaySignedIn: tokens.StaySignedIn,
                MustChangePassword: tokens.MustChangePassword,
                RequireMfaEnrollment: tokens.RequireMfaEnrollment,
                TargetTenantId: customerAccount.TenantId,
                TargetTenantCode: customerAccount.Tenant?.Code
            );
        }

        if (customerAccount.IsTwoFactorEnabled && !(userInfo.TrustIdpMfa || userInfo.MfaSatisfied))
        {
            if (_twoFactorTickets is null)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Unauthorized(ErrorCodes.ValidationFailed, _l["auth.twoFactorRequired"])
                );
            }

            var pendingToken = await _twoFactorTickets.IssueForCustomerAccountAsync(
                customerAccount.Id,
                "oidc",
                staySignedIn,
                ct
            );
            return new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: AccountPrincipalTypes.CustomerAccount,
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                Requires2FA: true,
                TwoFactorPendingToken: pendingToken,
                StaySignedIn: staySignedIn,
                TargetTenantId: customerAccount.TenantId,
                TargetTenantCode: customerAccount.Tenant?.Code
            );
        }

        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateCustomerAccountToken(
            customerAccount.Id,
            customerAccount.Username,
            customerAccount.TenantId
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var refreshExpiry = now.AddDays(staySignedIn ? 30 : 7);

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccount.Id,
            TenantId = customerAccount.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = refreshExpiry,
            AbsoluteExpiresAt = refreshExpiry,
            IpAddress = ipAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        customerAccount.LastLoginAt = now;
        await _unitOfWork.SaveChangesAsync(ct);
        await TryLogOidcCustomerAccountAttemptAsync(
            customerAccount.Username,
            true,
            $"OIDC ({userInfo.ProviderName})"
        );

        return new OidcAuthResult(
            RequiresWorkspaceSelection: false,
            Type: AccountPrincipalTypes.CustomerAccount,
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            ProviderName: userInfo.ProviderName,
            Email: userInfo.Email,
            StaySignedIn: staySignedIn,
            TargetTenantId: customerAccount.TenantId,
            TargetTenantCode: customerAccount.Tenant?.Code
        );
    }

    private async Task TryLogOidcCustomerAccountAttemptAsync(
        string identifier,
        bool success,
        string reason
    )
    {
        if (_auditService is null)
        {
            return;
        }

        try
        {
            await _auditService.LogLoginAttemptAsync(
                identifier,
                success,
                false,
                reason,
                CancellationToken.None
            );
        }
        catch
        {
            // Non-fatal telemetry: OIDC session issuance succeeds independently of audit sink failures.
        }
    }
}
