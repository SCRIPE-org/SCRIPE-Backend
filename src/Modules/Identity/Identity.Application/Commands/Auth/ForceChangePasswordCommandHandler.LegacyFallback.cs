using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

public sealed partial class ForceChangePasswordCommandHandler
{
    private async Task<Result<TokenResponse>> RotateLegacyFallbackAsync(
        Identity.Domain.Entities.User user,
        Identity.Domain.Entities.User userWithRoles,
        Guid? policyTenantId,
        RefreshToken? existingToken,
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        var revokedAt = _accountRevocationCache is not null
            ? await _accountRevocationCache.MarkRevokedAsync(user.Id, ct)
            : DateTimeOffset.UtcNow;

        var staySignedIn = existingToken?.StaySignedIn ?? false;
        var newRefreshTokenValue = _jwtService.GenerateRefreshToken();
        var issuedAtOffset = revokedAt.AddMilliseconds(5);
        var issuedAt = issuedAtOffset.UtcDateTime;
        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId,
            ImpersonatorUserId = null,
            Token = newRefreshTokenValue,
            CreatedAt = issuedAt,
            ExpiresAt = staySignedIn ? issuedAt.AddDays(7) : issuedAt.AddHours(24),
            AbsoluteExpiresAt = staySignedIn ? issuedAt.AddDays(30) : issuedAt.AddHours(24),
            StaySignedIn = staySignedIn,
            DeviceInfo = request.DeviceInfo ?? existingToken?.DeviceInfo,
            IpAddress = request.IpAddress ?? existingToken?.IpAddress,
        };

        if (existingToken is not null)
        {
            var rotationResult = await _unitOfWork.ExecuteInTransactionAsync(
                async transactionCt =>
                {
                    var revoked = await _refreshTokenRepository.TryRevokeAsync(
                        existingToken.Id,
                        "Replaced by forced first-login password change",
                        newRefreshTokenValue,
                        transactionCt
                    );
                    if (!revoked)
                    {
                        return Result.Failure(
                            Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"])
                        );
                    }

                    await _refreshTokenRepository.RevokeAllForUserAsync(
                        user.Id,
                        "Password changed on forced first login",
                        transactionCt
                    );
                    await _refreshTokenRepository.AddAsync(newRefreshToken, transactionCt);
                    await _unitOfWork.SaveChangesAsync(transactionCt);
                    return Result.Success();
                },
                ct
            );

            if (rotationResult.IsFailure)
            {
                return Result.Failure<TokenResponse>(rotationResult.Error);
            }
        }
        else
        {
            await _refreshTokenRepository.RevokeAllForUserAsync(
                user.Id,
                "Password changed on forced first login",
                ct
            );
            await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        userWithRoles.MustChangePassword = false;
        userWithRoles.PasswordLastChanged = user.PasswordLastChanged;

        var tokenData = _userSecurityService.ExtractTokenData(userWithRoles);
        _permissionCache.PrimeCache(
            user.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );

        var requireMfaEnrollment = false;
        if (!user.IsTwoFactorEnabled && _securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(policyTenantId, ct);
            if (policy.Mfa.Require2FA)
            {
                var hasPasskey =
                    _userPasskeyRepository is not null
                    && (await _userPasskeyRepository.GetByUserIdAsync(user.Id, ct)).Any(p =>
                        !p.IsDeleted
                    );
                requireMfaEnrollment = !hasPasskey;
            }
        }

        var accessToken = _jwtService.GenerateUserToken(
            user.Id,
            user.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            mustChangePassword: false,
            impersonatorUserId: null,
            requireMfaEnrollment: requireMfaEnrollment,
            issuedAtUtc: issuedAtOffset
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
            if (subInfo is not null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<UserResponse>(userWithRoles);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordChanged,
            JsonSerializer.Serialize(
                new
                {
                    UserId = user.Id,
                    Username = user.Username,
                    Method = "ForceChangePassword",
                }
            ),
            ct
        );

        _logger.LogInformation(
            "User {UserId} completed forced first-login password change in active session",
            user.Id
        );

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(issuedAtOffset);
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = issuedAtOffset.UtcDateTime.AddMinutes(minutes);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
            ExpiresAt: expiresAt,
            StaySignedIn: staySignedIn,
            MustChangePassword: false,
            RequireMfaEnrollment: requireMfaEnrollment,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
