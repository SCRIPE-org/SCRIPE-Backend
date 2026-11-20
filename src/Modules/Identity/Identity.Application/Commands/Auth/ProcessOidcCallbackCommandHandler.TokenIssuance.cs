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
            return Result.Failure<OidcAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"])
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
                ProviderName: userInfo.ProviderName,
                Email: userInfo.Email,
                Requires2FA: true,
                TwoFactorPendingToken: pendingToken,
                StaySignedIn: staySignedIn
            );
        }

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(staySignedIn ? 30 : 7),
            IpAddress = ipAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return new OidcAuthResult(
            RequiresWorkspaceSelection: false,
            Type: "user",
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            ProviderName: userInfo.ProviderName,
            Email: userInfo.Email,
            StaySignedIn: staySignedIn
        );
    }
}
