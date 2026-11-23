using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Token issuance and in-session refresh rotation half of <see cref="ForceChangePasswordCommandHandler"/>.
/// </summary>
public sealed partial class ForceChangePasswordCommandHandler
{
    private async Task<Result<TokenResponse>> RotateSessionAndIssueTokensAsync(
        Identity.Domain.Entities.Admin admin,
        Identity.Domain.Entities.Admin adminWithRoles,
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        RefreshToken? existingToken = null;
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var candidate = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);
            if (
                candidate is not null
                && candidate.AdminId == admin.Id
                && candidate.RevokedAt is null
                && candidate.ExpiresAt > DateTime.UtcNow
            )
            {
                existingToken = candidate;
            }
        }

        if (existingToken?.ImpersonatorAdminId is not null)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var revokedAt = _accountRevocationCache is not null
            ? await _accountRevocationCache.MarkRevokedAsync(admin.Id, ct)
            : DateTimeOffset.UtcNow;

        var staySignedIn = existingToken?.StaySignedIn ?? false;
        var newRefreshTokenValue = _jwtService.GenerateRefreshToken();
        var issuedAtOffset = revokedAt.AddMilliseconds(5);
        var issuedAt = issuedAtOffset.UtcDateTime;
        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            ImpersonatorAdminId = null,
            Token = newRefreshTokenValue,
            CreatedAt = issuedAt,
            ExpiresAt = staySignedIn ? issuedAt.AddDays(7) : issuedAt.AddHours(24),
            StaySignedIn = staySignedIn,
            DeviceInfo = request.DeviceInfo ?? existingToken?.DeviceInfo,
            IpAddress = request.IpAddress ?? existingToken?.IpAddress,
        };

        if (existingToken is not null)
        {
            var rotated = await _unitOfWork.ExecuteInTransactionAsync(
                async transactionCt =>
                {
                    var revoked = await _refreshTokenRepository.TryRevokeAsync(
                        existingToken.Id,
                        "Replaced by forced first-login password change",
                        newRefreshTokenValue,
                        transactionCt
                    );
                    if (!revoked)
                        return false;

                    await _refreshTokenRepository.RevokeAllForAdminAsync(
                        admin.Id,
                        "Password changed on forced first login",
                        transactionCt
                    );
                    await _refreshTokenRepository.AddAsync(newRefreshToken, transactionCt);
                    await _unitOfWork.SaveChangesAsync(transactionCt);
                    return true;
                },
                ct
            );

            if (!rotated)
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }
        }
        else
        {
            await _refreshTokenRepository.RevokeAllForAdminAsync(
                admin.Id,
                "Password changed on forced first login",
                ct
            );
            await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        adminWithRoles.MustChangePassword = false;
        adminWithRoles.PasswordLastChanged = admin.PasswordLastChanged;

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var requireMfaEnrollment = false;
        if (!admin.IsTwoFactorEnabled && _securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                adminWithRoles.TenantId,
                ct
            );
            if (policy.Mfa.Require2FA)
            {
                var hasPasskey =
                    _adminPasskeyRepository is not null
                    && (
                        await _adminPasskeyRepository.GetByAdminIdAsync(admin.Id, ct)
                    ).Any(p => !p.IsDeleted);
                requireMfaEnrollment = !hasPasskey;
            }
        }

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            mustChangePassword: false,
            impersonatorAdminId: null,
            requireMfaEnrollment: requireMfaEnrollment,
            issuedAtUtc: issuedAtOffset
        );

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<AdminResponse>(adminWithRoles);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasswordChanged,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    Username = admin.Username,
                    Method = "ForceChangePassword",
                }
            ),
            ct
        );

        _logger.LogInformation(
            "Admin {AdminId} completed forced first-login password change in active session",
            admin.Id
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
