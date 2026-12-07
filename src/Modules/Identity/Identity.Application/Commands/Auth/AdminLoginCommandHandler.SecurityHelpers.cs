using System.Diagnostics;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared security, legacy-session fallback, and workspace-projection helpers for <see cref="AdminLoginCommandHandler"/>.
/// </summary>
public partial class AdminLoginCommandHandler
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

    private async Task<Result<TokenResponse>> IssueLegacyDirectAdminSessionAsync(
        AdminEntity admin,
        AdminLoginCommand request,
        long dbQueryMs,
        long pwdHashMs,
        Stopwatch sw,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        if (admin.TenantId.HasValue)
        {
            var isExpired = await _tenantPasswordValidator.IsPasswordExpiredAsync(
                admin.PasswordLastChanged,
                admin.TenantId,
                ct
            );
            if (isExpired && !admin.MustChangePassword)
            {
                admin.MustChangePassword = true;
                await _unitOfWork.SaveChangesAsync(ct);
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.PasswordExpired,
                    $"Password expired for admin '{request.Identifier}' — forcing change",
                    ct
                );
            }
        }

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        sw.Restart();
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        sw.Stop();
        var tokenGenMs = sw.ElapsedMilliseconds;

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            TenantId = admin.TenantId,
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
        admin.LastLoginAt = DateTime.UtcNow;
        admin.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);

        return await BuildAuthenticatedTokenResponseAsync(
            admin,
            adminWithRoles,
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
        AdminEntity admin,
        bool pwdVerified,
        bool isLocked,
        DateTime? lockedUntil
    )
    {
        var isDisabled = false;
        string? disabledReason = null;

        if (admin.Tenant?.IsSuspended == true)
        {
            isDisabled = true;
            disabledReason = _l["auth.tenantSuspended"];
        }
        else if (admin.TenantId.HasValue && admin.Tenant?.IsActive == false)
        {
            isDisabled = true;
            disabledReason = _l["auth.tenantDeactivated"];
        }
        else if (!admin.IsActive)
        {
            isDisabled = true;
            disabledReason = _l["auth.accountDeactivated"];
        }

        return new WorkspaceChoiceDto(
            TenantId: admin.TenantId.HasValue ? _idEncryption.Encrypt(admin.TenantId.Value) : "",
            TenantCode: admin.Tenant?.Code ?? "",
            TenantName: admin.Tenant?.Name
                ?? (admin.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
            LogoUrl: admin.Tenant?.Settings?.LogoUrl,
            IsPlatformAdmin: admin.TenantId == null,
            IsActivated: admin.IsAccountActivated,
            IsDisabled: isDisabled,
            DisabledReason: disabledReason,
            IsPasswordVerified: pwdVerified,
            IsLocked: isLocked,
            LockedUntil: lockedUntil
        );
    }
}
