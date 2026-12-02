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
        Result<Identity.Domain.Entities.Admin?>
    > ResolveAndValidatePasskeyTenantHealthAsync(
        Identity.Domain.Entities.Admin admin,
        CancellationToken ct
    )
    {
        if (!admin.TenantId.HasValue)
            return Result.Success<Identity.Domain.Entities.Admin?>(null);

        if (admin.Tenant is not null)
        {
            var inlineTenantError = await ValidateTenantRecordAsync(admin, admin.Username, ct);
            if (inlineTenantError is not null)
                return inlineTenantError;
        }

        // Always load the full role/permission/tenant graph so EF fixup on admin.Tenant
        // never bypasses GetWithRolesAsync and mints a permissionless session.
        var loadedWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (loadedWithRoles is null)
        {
            if (admin.Tenant is not null)
                return Result.Success<Identity.Domain.Entities.Admin?>(null);

            _logger.LogWarning(
                "Passkey authentication failed: admin {AdminId} with roles not found.",
                admin.Id
            );
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var tenantError = await ValidateTenantRecordAsync(loadedWithRoles, admin.Username, ct);
        if (tenantError is not null)
            return tenantError;

        return Result.Success<Identity.Domain.Entities.Admin?>(loadedWithRoles);
    }

    private async Task<Error?> ValidateTenantRecordAsync(
        Identity.Domain.Entities.Admin loaded,
        string fallbackUsername,
        CancellationToken ct
    )
    {
        var auditUsername = loaded.Username ?? fallbackUsername;
        if (loaded.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            await _auditService.LogLoginAttemptAsync(
                auditUsername,
                false,
                true,
                "Tenant inactive or deleted (passkey)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        if (loaded.Tenant is { IsSuspended: true })
        {
            var locKey =
                loaded.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            await _auditService.LogLoginAttemptAsync(
                auditUsername,
                false,
                true,
                "Tenant suspended (passkey)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        return null;
    }

    /// <summary>
    /// Enforces hybrid MFA policy (AAL2+ passkeys satisfy MFA), primes caches, issues session tokens.
    /// </summary>
    private async Task<Result<TokenResponse>> IssuePasskeyTokenResponseAsync(
        Identity.Domain.Entities.Admin admin,
        bool mfaSatisfied,
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct,
        Identity.Domain.Entities.Admin? adminWithRoles = null
    )
    {
        if (admin.TenantId.HasValue && adminWithRoles is null)
        {
            var tenantCheck = await ResolveAndValidatePasskeyTenantHealthAsync(admin, ct);
            if (tenantCheck.IsFailure)
                return tenantCheck.Error;
            adminWithRoles = tenantCheck.Value;
        }

        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    PreloadedAdminWithRoles: adminWithRoles,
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
                    admin.Username,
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
                            admin.Username
                        ),
                    TaskContinuationOptions.OnlyOnFaulted
                );

            _logger.LogInformation("Admin {AdminId} logged in via passkey (AAL2+)", admin.Id);
            return session.Value.Tokens;
        }

        if (
            HybridMfaPolicy.RequiresSecondFactor(
                admin,
                trustIdpMfa: false,
                mfaSatisfied: mfaSatisfied
            )
        )
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueAsync(admin.Id, "passkey", request.StaySignedIn, ct)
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

        adminWithRoles ??= await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
        {
            _logger.LogWarning(
                "Passkey authentication token issuance failed: admin {AdminId} with roles not found.",
                admin.Id
            );
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (adminWithRoles.Tenant is not null)
        {
            var tenantError = await ValidateTenantRecordAsync(adminWithRoles, admin.Username, ct);
            if (tenantError is not null)
                return tenantError;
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

        var now = DateTime.UtcNow;
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = request.StaySignedIn ? now.AddDays(7) : now.AddHours(24),
            AbsoluteExpiresAt = request.StaySignedIn ? now.AddDays(30) : now.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        admin.LastLoginAt = now;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        _ = _auditService
            .LogLoginAttemptAsync(
                admin.Username,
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
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
