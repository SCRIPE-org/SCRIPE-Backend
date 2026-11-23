using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="VerifyPhoneOtpLoginCommandHandler"/>.
/// </summary>
public sealed partial class VerifyPhoneOtpLoginCommandHandler
{
    // ── Single-admin OTP verification (tenant-scoped path + single-workspace discovery) ──
    private async Task<Result<TokenResponse>> VerifySingleAdminAsync(
        Identity.Domain.Entities.Admin admin,
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        // Gate: tenant status (parity with password login).
        if (!IsTenantUsable(admin))
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Tenant is deactivated or suspended",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountDeactivated,
                admin.Tenant!.IsSuspended
                    ? _l["auth.tenantSuspended"]
                    : _l["auth.tenantDeactivated"]
            );
        }

        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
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
                ErrorCodes.AccountNotActivated,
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
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        // Single-use + attempt cap are enforced atomically inside IOtpService.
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

    // ── Token issuance (shared with magic link via PasswordlessSessionIssuer) ─────
    private async Task<Result<TokenResponse>> IssueTokenAsync(
        Identity.Domain.Entities.Admin admin,
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        var issued = await _sessionIssuer.IssueAsync(
            admin,
            TwoFactorSource,
            request.StaySignedIn,
            request.DeviceInfo,
            request.IpAddress,
            ct
        );
        if (!issued.IsSuccess)
            return issued;

        var response = issued.Value;

        // 2FA challenge: no session yet — the audit entry is written by the 2FA completion step.
        if (response.Requires2FA)
            return response;

        try
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                true,
                true,
                "Phone OTP",
                CancellationToken.None
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Audit log failed for phone OTP login (admin {AdminId})",
                admin.Id
            );
        }

        // Subscription status fallback only if not already populated by PasswordlessSessionIssuer
        if (admin.TenantId.HasValue && string.IsNullOrEmpty(response.SubscriptionStatus))
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                response = response with
                {
                    SubscriptionStatus = subInfo.Status,
                    GracePhase = subInfo.GracePhase,
                    EditionName = subInfo.EditionName,
                };
            }
        }

        _logger.LogInformation("Admin {AdminId} logged in via phone OTP", admin.Id);

        return response;
    }
}
