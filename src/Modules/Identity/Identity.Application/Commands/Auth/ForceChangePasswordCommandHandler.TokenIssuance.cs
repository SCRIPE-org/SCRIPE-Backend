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

        if (existingToken?.ImpersonatorAdminId is Guid impersonatorId)
        {
            if (
                _accountRevocationCache is not null
                && await _accountRevocationCache.IsTokenRevokedAsync(
                    impersonatorId,
                    existingToken.CreatedAt,
                    ct
                )
            )
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }

            var impersonator = await _adminRepository.GetWithRolesAsync(impersonatorId, ct);
            if (
                impersonator is null
                || !impersonator.IsActive
                || impersonator.IsDeleted
                || !impersonator.IsAccountActivated
                || (
                    impersonator.TenantId.HasValue
                    && impersonator.Tenant is { } impTenant
                    && (!impTenant.IsActive || impTenant.IsDeleted || impTenant.IsSuspended)
                )
            )
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );
            }

            if (impersonator.LockoutEnd.HasValue && impersonator.LockoutEnd > DateTime.UtcNow)
            {
                return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
            }
        }

        if (_accountRevocationCache is not null)
        {
            await _accountRevocationCache.MarkRevokedAsync(admin.Id, ct);
        }

        var isImpersonatedSession = existingToken?.ImpersonatorAdminId.HasValue == true;
        var staySignedIn = !isImpersonatedSession && (existingToken?.StaySignedIn ?? false);
        var newRefreshTokenValue = _jwtService.GenerateRefreshToken();
        var issuedAt = DateTime.UtcNow.AddMilliseconds(2);
        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            ImpersonatorAdminId = existingToken?.ImpersonatorAdminId,
            Token = newRefreshTokenValue,
            CreatedAt = issuedAt,
            ExpiresAt = isImpersonatedSession
                ? existingToken!.ExpiresAt
                : (staySignedIn ? issuedAt.AddDays(7) : issuedAt.AddHours(24)),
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

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            mustChangePassword: false,
            impersonatorAdminId: existingToken?.ImpersonatorAdminId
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
            AuditEventTypes.PasswordChange,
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

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            StaySignedIn: staySignedIn,
            MustChangePassword: false,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
