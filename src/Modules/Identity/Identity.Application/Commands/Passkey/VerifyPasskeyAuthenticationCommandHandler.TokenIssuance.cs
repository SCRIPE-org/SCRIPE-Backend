using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Partial implementation of <see cref="VerifyPasskeyAuthenticationHandler"/>.
/// </summary>
public sealed partial class VerifyPasskeyAuthenticationHandler
{
    private async Task<
        Result<Identity.Domain.Entities.User?>
    > ResolveAndValidatePasskeyTenantHealthAsync(
        Identity.Domain.Entities.User user,
        CancellationToken ct
    )
    {
        if (!user.TenantId.HasValue)
            return Result.Success<Identity.Domain.Entities.User?>(null);

        if (user.Tenant is not null)
        {
            var inlineTenantError = await ValidateTenantRecordAsync(user, user.Username, ct);
            if (inlineTenantError is not null)
                return inlineTenantError;
        }

        // Always load the full role/permission/tenant graph so EF fixup on user.Tenant
        // never bypasses GetWithRolesAsync and mints a permissionless session.
        var loadedWithRoles = await _userRepository.GetWithRolesAsync(user.Id, ct);
        if (loadedWithRoles is null)
        {
            if (user.Tenant is not null)
                return Result.Success<Identity.Domain.Entities.User?>(null);

            _logger.LogWarning(
                "Passkey authentication failed: user {UserId} with roles not found.",
                user.Id
            );
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var tenantError = await ValidateTenantRecordAsync(loadedWithRoles, user.Username, ct);
        if (tenantError is not null)
            return tenantError;

        return Result.Success<Identity.Domain.Entities.User?>(loadedWithRoles);
    }

    /// <summary>
    /// Enforces hybrid MFA policy (AAL2+ passkeys satisfy MFA), primes caches, issues session tokens.
    /// </summary>
    private async Task<Result<TokenResponse>> IssuePasskeyTokenResponseAsync(
        Identity.Domain.Entities.User user,
        bool mfaSatisfied,
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct,
        Identity.Domain.Entities.User? userWithRoles = null
    )
    {
        if (user.TenantId.HasValue && userWithRoles is null)
        {
            var tenantCheck = await ResolveAndValidatePasskeyTenantHealthAsync(user, ct);
            if (tenantCheck.IsFailure)
                return tenantCheck.Error;
            userWithRoles = tenantCheck.Value;
        }

        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
                    PreloadedUserWithRoles: userWithRoles,
                    StaySignedIn: request.StaySignedIn,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TrustIdpMfa: false,
                    MfaSatisfied: mfaSatisfied,
                    TwoFactorSource: "passkey",
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (session.IsFailure)
                return session.Error;

            if (session.Value.UsedPendingTicketChallenge)
            {
                await _unitOfWork.SaveChangesAsync(ct);
                return session.Value.Tokens;
            }

            _ = _auditService
                .LogLoginAttemptAsync(
                    user.Username,
                    true,
                    true,
                    mfaSatisfied ? "Passkey (AAL2+)" : "Passkey (UP)",
                    CancellationToken.None
                )
                .ContinueWith(
                    t =>
                        _logger.LogWarning(
                            t.Exception,
                            "Audit log failed for passkey login: {Username}",
                            user.Username
                        ),
                    TaskContinuationOptions.OnlyOnFaulted
                );

            _logger.LogInformation("User {UserId} logged in via passkey (AAL2+)", user.Id);
            return session.Value.Tokens;
        }

        if (
            HybridMfaPolicy.RequiresSecondFactor(
                user,
                trustIdpMfa: false,
                mfaSatisfied: mfaSatisfied
            )
        )
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueAsync(user.Id, "passkey", request.StaySignedIn, ct)
                : null;
            await _unitOfWork.SaveChangesAsync(ct);
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true,
                StaySignedIn: request.StaySignedIn,
                TwoFactorPendingToken: pendingToken
            );
        }

        userWithRoles ??= await _userRepository.GetWithRolesAsync(user.Id, ct);
        if (userWithRoles is null)
        {
            _logger.LogWarning(
                "Passkey authentication token issuance failed: user {UserId} with roles not found.",
                user.Id
            );
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (userWithRoles.Tenant is not null)
        {
            var tenantError = await ValidateTenantRecordAsync(userWithRoles, user.Username, ct);
            if (tenantError is not null)
                return tenantError;
        }

        var tokenData = _userSecurityService.ExtractTokenData(userWithRoles);

        _permissionCache.PrimeCache(
            user.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );

        var accessToken = _jwtService.GenerateUserToken(
            user.Id,
            user.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            user.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var now = DateTime.UtcNow;
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = request.StaySignedIn ? now.AddDays(7) : now.AddHours(24),
            AbsoluteExpiresAt = request.StaySignedIn ? now.AddDays(30) : now.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = now;
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        _ = _auditService
            .LogLoginAttemptAsync(
                user.Username,
                true,
                true,
                mfaSatisfied ? "Passkey (AAL2+)" : "Passkey (UP)",
                CancellationToken.None
            )
            .ContinueWith(
                t =>
                    _logger.LogWarning(
                        t.Exception,
                        "Audit log failed for passkey login: {Username}",
                        user.Username
                    ),
                TaskContinuationOptions.OnlyOnFaulted
            );

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        if (user.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                user.TenantId.Value,
                ct
            );
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<Identity.Application.DTOs.User.UserResponse>(
            userWithRoles
        );

        _logger.LogInformation("User {UserId} logged in via passkey (AAL2+)", user.Id);

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(
            new DateTimeOffset(now, TimeSpan.Zero)
        );
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = now.AddMinutes(minutes);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: expiresAt,
            StaySignedIn: request.StaySignedIn,
            MustChangePassword: user.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
