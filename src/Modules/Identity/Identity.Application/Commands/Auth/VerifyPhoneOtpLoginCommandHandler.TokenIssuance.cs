using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="VerifyPhoneOtpLoginCommandHandler"/>.
/// </summary>
public sealed partial class VerifyPhoneOtpLoginCommandHandler
{
    // ── Single-admin OTP verification (tenant-scoped path) ────────────────────────
    private async Task<Result<TokenResponse>> VerifySingleAdminAsync(
        Identity.Domain.Entities.Admin admin,
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account not activated",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                _l["auth.accountNotActivated"]
            );
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account locked out",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountLocked"]);
        }

        var otpResult = await _otpService.VerifyOtpAsync(
            admin.Email,
            request.Code,
            OtpPurpose.PhoneOtpLogin,
            ct
        );

        if (!otpResult.IsValid)
        {
            _logger.LogWarning(
                "Phone OTP verification failed for admin {AdminId}. Remaining: {Remaining}",
                admin.Id,
                otpResult.RemainingAttempts
            );
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Invalid phone OTP",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidOtp"]);
        }

        return await IssueTokenAsync(admin, request, ct);
    }

    // ── Token issuance (shared between single and selected workspace paths) ───────
    private async Task<Result<TokenResponse>> IssueTokenAsync(
        Identity.Domain.Entities.Admin admin,
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        // Check if 2FA is enabled — return challenge
        if (admin.IsTwoFactorEnabled)
        {
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
        }

        // Load full role/permission graph
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime permission cache
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // Generate tokens
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        // Store refresh token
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

        // Update login metadata
        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit (fire-and-forget)
        _ = _auditService
            .LogLoginAttemptAsync(
                request.Identifier,
                true,
                true,
                "Phone OTP",
                CancellationToken.None
            )
            .ContinueWith(
                t =>
                    _logger.LogWarning(
                        t.Exception,
                        "Audit log failed for phone OTP login: {Identifier}",
                        request.Identifier
                    ),
                TaskContinuationOptions.OnlyOnFaulted
            );

        // Subscription status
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

        _logger.LogInformation("Admin {AdminId} logged in via phone OTP", admin.Id);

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
