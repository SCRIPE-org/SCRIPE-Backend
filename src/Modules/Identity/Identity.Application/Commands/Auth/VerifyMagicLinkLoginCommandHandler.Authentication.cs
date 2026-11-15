using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="VerifyMagicLinkLoginCommandHandler"/>.
/// </summary>
public sealed partial class VerifyMagicLinkLoginCommandHandler
{
    // ── Tenant-scoped verify (second step or tenant-domain flow) ─────────────────
    private async Task<Result<TokenResponse>> VerifyForSingleTenantAsync(
        string tokenHash,
        Guid tenantId,
        VerifyMagicLinkLoginCommand request,
        CancellationToken ct
    )
    {
        // Load ALL admins sharing this hash so we can:
        //   (a) correctly locate the admin for the requested tenant (prevents wrong-admin
        //       return when GetByMagicLinkTokenHashAsync returns an arbitrary first match), and
        //   (b) consume the token on every workspace atomically — one click ends the
        //       magic link for all workspaces, preventing cross-workspace replay.
        var allAdmins = await _adminRepository.GetAllByMagicLinkTokenHashAsync(tokenHash, ct);

        if (allAdmins.Count == 0)
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );

        var admin = allAdmins.FirstOrDefault(a => a.TenantId == tenantId);

        if (
            admin is null
            || admin.MagicLinkTokenExpiry is null
            || admin.MagicLinkTokenExpiry < DateTime.UtcNow
        )
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );
        }

        if (!admin.IsActive || !admin.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (admin.Tenant?.IsSuspended == true)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        // Consume token on ALL workspaces — prevents replay to any other workspace.
        return await AuthenticateAdminAsync(admin, allAdmins, request, ct);
    }

    // ── Shared authentication logic ───────────────────────────────────────────────
    private async Task<Result<TokenResponse>> AuthenticateAdminAsync(
        AdminEntity admin,
        IReadOnlyList<AdminEntity> allAdminsToConsume,
        VerifyMagicLinkLoginCommand request,
        CancellationToken ct
    )
    {
        // Consume the token immediately (single-use) on ALL records sharing this hash
        // to prevent replay attacks across workspaces.
        foreach (var a in allAdminsToConsume)
        {
            a.MagicLinkTokenHash = null;
            a.MagicLinkTokenExpiry = null;
        }

        // SF-2: magic-link login previously skipped the 2FA gate entirely, letting a
        // 2FA-enabled admin reach a full session with nothing but access to their inbox.
        // Mirror AdminLoginCommandHandler / VerifyPhoneOtpLoginCommandHandler: the link is
        // still consumed above (single-use, so it can't be replayed either way), but we stop
        // short of issuing a session — the frontend routes through the existing 2FA-completion
        // step, same as password login.
        if (admin.IsTwoFactorEnabled)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
        }

        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;

        // Issue JWT
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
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
        await _unitOfWork.SaveChangesAsync(ct);

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: admin.MustChangePassword,
            UserProfile: userProfile,
            DefaultRedirectPath: "/"
        );
    }
}
