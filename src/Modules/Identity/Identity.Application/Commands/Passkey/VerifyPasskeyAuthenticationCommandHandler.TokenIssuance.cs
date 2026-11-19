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
    /// <summary>
    /// Enforces two-factor challenge, primes the permission cache, stores the refresh token, and builds the token response.
    /// </summary>
    private async Task<Result<TokenResponse>> IssuePasskeyTokenResponseAsync(
        Identity.Domain.Entities.Admin admin,
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        Identity.Domain.Entities.Admin? adminWithRoles = null;
        if (admin.TenantId.HasValue)
        {
            adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
            if (adminWithRoles is null)
            {
                _logger.LogWarning(
                    "Passkey authentication token issuance failed: admin {AdminId} with roles not found.",
                    admin.Id
                );
                return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (adminWithRoles.Tenant is { IsActive: false } or { IsDeleted: true })
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantSuspended"]
                );
            }

            if (adminWithRoles.Tenant is { IsSuspended: true })
            {
                var locKey =
                    adminWithRoles.Tenant.SuspensionType == "Canceled"
                        ? "auth.tenantCanceled"
                        : "auth.tenantSuspended";
                return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
            }
        }

        if (admin.IsTwoFactorEnabled)
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueAsync(admin.Id, "passkey", false, ct)
                : null;
            await _unitOfWork.SaveChangesAsync(ct);
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true,
                TwoFactorPendingToken: pendingToken
            );
        }

        adminWithRoles ??= await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
        {
            _logger.LogWarning(
                "Passkey authentication token issuance failed: admin {AdminId} with roles not found.",
                admin.Id
            );
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (adminWithRoles.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        if (adminWithRoles.Tenant is { IsSuspended: true })
        {
            var locKey =
                adminWithRoles.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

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
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        _ = _auditService
            .LogLoginAttemptAsync(
                admin.Username,
                true,
                true,
                "Passkey (AAL2+)",
                CancellationToken.None
            )
            .ContinueWith(
                t =>
                    _logger.LogWarning(
                        t.Exception,
                        "Audit log failed for passkey login: {Username}",
                        admin.Username
                    ),
                TaskContinuationOptions.OnlyOnFaulted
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
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        _logger.LogInformation("Admin {AdminId} logged in via passkey (AAL2+)", admin.Id);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
