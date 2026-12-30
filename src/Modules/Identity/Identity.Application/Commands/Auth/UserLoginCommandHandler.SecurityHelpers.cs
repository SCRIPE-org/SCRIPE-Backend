using System.Diagnostics;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared security, legacy-session fallback, and workspace-projection helpers for <see cref="UserLoginCommandHandler"/>.
/// </summary>
public partial class UserLoginCommandHandler
{
    private async Task<Result<TokenResponse>> FailWithDummyPasswordVerifyAsync(
        string identifier,
        string password,
        string auditReason,
        CancellationToken ct
    )
    {
        ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, password);
        await _auditService.LogLoginAttemptAsync(identifier, false, true, auditReason, ct);
        return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
    }

    private async Task<Result<TokenResponse>> IssueLegacyDirectUserSessionAsync(
        DomainUser user,
        UserLoginCommand request,
        long dbQueryMs,
        long pwdHashMs,
        Stopwatch sw,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        if (user.TenantId.HasValue)
        {
            var isExpired = await _tenantPasswordValidator.IsPasswordExpiredAsync(
                user.PasswordLastChanged,
                user.TenantId,
                ct
            );
            if (isExpired && !user.MustChangePassword)
            {
                user.MustChangePassword = true;
                await _unitOfWork.SaveChangesAsync(ct);
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.PasswordExpired,
                    $"Password expired for user '{request.Identifier}' — forcing change",
                    ct
                );
            }
        }

        var userWithRoles = await _userRepository.GetWithRolesAsync(user.Id, ct);
        if (userWithRoles == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));

        var tokenData = _userSecurityService.ExtractTokenData(userWithRoles);
        _permissionCache.PrimeCache(
            user.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );

        sw.Restart();
        var accessToken = _jwtService.GenerateUserToken(
            user.Id,
            user.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            user.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        sw.Stop();
        var tokenGenMs = sw.ElapsedMilliseconds;

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = request.StaySignedIn
                ? DateTime.UtcNow.AddDays(7)
                : DateTime.UtcNow.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);
        user.LastLoginAt = DateTime.UtcNow;
        user.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);

        return await BuildAuthenticatedTokenResponseAsync(
            user,
            userWithRoles,
            tokenData,
            request,
            accessToken,
            refreshTokenValue,
            dbQueryMs,
            pwdHashMs,
            tokenGenMs,
            totalSw,
            ct
        );
    }

    private WorkspaceChoiceDto ToWorkspaceChoiceDto(
        DomainUser user,
        bool pwdVerified,
        bool isLocked,
        DateTime? lockedUntil
    )
    {
        var isDisabled = false;
        string? disabledReason = null;

        if (user.Tenant?.IsSuspended == true)
        {
            isDisabled = true;
            disabledReason = _l["auth.tenantSuspended"];
        }
        else if (user.TenantId.HasValue && user.Tenant?.IsActive == false)
        {
            isDisabled = true;
            disabledReason = _l["auth.tenantDeactivated"];
        }
        else if (!user.IsActive)
        {
            isDisabled = true;
            disabledReason = _l["auth.accountDeactivated"];
        }

        return new WorkspaceChoiceDto(
            TenantId: user.TenantId.HasValue ? _idEncryption.Encrypt(user.TenantId.Value) : "",
            TenantCode: user.Tenant?.Code ?? "",
            TenantName: user.Tenant?.Name
                ?? (user.TenantId == null ? _l["auth.platformManagement"] : "Unknown"),
            LogoUrl: user.Tenant?.Settings?.LogoUrl,
            IsPlatformUser: user.TenantId == null,
            IsActivated: user.IsAccountActivated,
            IsDisabled: isDisabled,
            DisabledReason: disabledReason,
            IsPasswordVerified: pwdVerified,
            IsLocked: isLocked,
            LockedUntil: lockedUntil
        );
    }
}
