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
    // ── Single-user OTP verification (tenant-scoped path + single-workspace discovery) ──
    private async Task<Result<TokenResponse>> VerifySingleUserAsync(
        Identity.Domain.Entities.User user,
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        // Gate: tenant status (parity with password login).
        if (!IsTenantUsable(user))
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
                user.Tenant!.IsSuspended
                    ? _l["auth.tenantSuspended"]
                    : _l["auth.tenantDeactivated"]
            );
        }

        if (!user.IsActive)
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

        if (!user.IsAccountActivated)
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

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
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
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        // Single-use + attempt cap are enforced atomically inside IOtpService.
        var otpResult = await _otpService.VerifyOtpAsync(
            user.Email,
            request.Code,
            OtpPurpose.PhoneOtpLogin,
            ct
        );

        if (!otpResult.IsValid)
        {
            _logger.LogWarning(
                "Phone OTP verification failed for user {UserId}. Remaining: {Remaining}",
                user.Id,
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

        return await IssueTokenAsync(user, request, ct);
    }

    // ── Token issuance (shared with magic link via PasswordlessSessionIssuer) ─────
    private async Task<Result<TokenResponse>> IssueTokenAsync(
        Identity.Domain.Entities.User user,
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        var issued = await _sessionIssuer.IssueAsync(
            user,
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
                "Audit log failed for phone OTP login (user {UserId})",
                user.Id
            );
        }

        // Subscription status fallback only if not already populated by PasswordlessSessionIssuer
        if (user.TenantId.HasValue && string.IsNullOrEmpty(response.SubscriptionStatus))
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                user.TenantId.Value,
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

        _logger.LogInformation("User {UserId} logged in via phone OTP", user.Id);

        return response;
    }
}
