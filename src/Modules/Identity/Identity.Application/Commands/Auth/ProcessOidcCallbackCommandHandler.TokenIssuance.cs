using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Session issuance half of <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    /// <summary>
    /// Finishes an admin login through the shared <see cref="IExternalAdminSessionService"/>
    /// (lockout, suspension, hybrid IdP MFA trust, token issuance).
    /// </summary>
    private async Task<Result<OidcAuthResult>> CompleteAdminLoginAsync(
        Guid adminId,
        OidcUserInfo userInfo,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct
    )
    {
        var outcome = await _adminSessionService.CompleteLoginAsync(
            adminId,
            source: "oidc",
            trustIdpMfa: userInfo.TrustIdpMfa,
            mfaSatisfied: userInfo.MfaSatisfied,
            staySignedIn,
            ipAddress,
            ct
        );
        if (!outcome.IsSuccess)
            return Result.Failure<OidcAuthResult>(outcome.Error);

        return OidcAuthResult.FromExternalLogin(
            outcome.Value,
            userInfo.ProviderName,
            userInfo.Email
        );
    }

    private async Task<Result<OidcAuthResult>> IssueUserTokensAsync(
        Guid userId,
        OidcUserInfo userInfo,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct
    )
    {
        var user = await _userRepository.GetByIdTrackedWithTenantAsync(userId, ct);
        if (user is null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        if (userInfo.TenantId.HasValue && user.TenantId != userInfo.TenantId.Value)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
            );
        }

        if (user.Tenant is null || !user.Tenant.IsActive || user.Tenant.IsDeleted)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
            );
        }

        if (user.Tenant.IsSuspended)
        {
            var locKey =
                user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
            );
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            await TryLogOidcUserAttemptAsync(user.Username, false, "User locked out");
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                )
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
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
                    Type: "user",
                    ProviderName: userInfo.ProviderName,
                    Email: userInfo.Email,
                    Requires2FA: true,
                    TwoFactorPendingToken: tokens.TwoFactorPendingToken,
                    StaySignedIn: staySignedIn
                );
            }

            await TryLogOidcUserAttemptAsync(user.Username, true, $"OIDC ({userInfo.ProviderName})");

            return new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: "user",
                AccessToken: tokens.AccessToken,
                RefreshToken: tokens.RefreshToken,
                ExpiresAt: tokens.ExpiresAt,
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                StaySignedIn: tokens.StaySignedIn,
                MustChangePassword: tokens.MustChangePassword,
                RequireMfaEnrollment: tokens.RequireMfaEnrollment
            );
        }

        if (user.IsTwoFactorEnabled && !(userInfo.TrustIdpMfa || userInfo.MfaSatisfied))
        {
            if (_twoFactorTickets is null)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Unauthorized(ErrorCodes.ValidationFailed, _l["auth.twoFactorRequired"])
                );
            }

            var pendingToken = await _twoFactorTickets.IssueForUserAsync(
                user.Id,
                "oidc",
                staySignedIn,
                ct
            );
            return new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: "user",
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                Requires2FA: true,
                TwoFactorPendingToken: pendingToken,
                StaySignedIn: staySignedIn
            );
        }

        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var refreshExpiry = now.AddDays(staySignedIn ? 30 : 7);

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = refreshExpiry,
            AbsoluteExpiresAt = refreshExpiry,
            IpAddress = ipAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = now;
        await _unitOfWork.SaveChangesAsync(ct);
        await TryLogOidcUserAttemptAsync(user.Username, true, $"OIDC ({userInfo.ProviderName})");

        return new OidcAuthResult(
            RequiresWorkspaceSelection: false,
            Type: "user",
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            ProviderName: userInfo.ProviderName,
            Email: userInfo.Email,
            StaySignedIn: staySignedIn
        );
    }

    private async Task TryLogOidcUserAttemptAsync(string identifier, bool success, string reason)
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
