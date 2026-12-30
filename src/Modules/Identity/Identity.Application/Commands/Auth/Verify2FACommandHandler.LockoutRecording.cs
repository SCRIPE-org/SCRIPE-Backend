using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Lockout policy evaluation, audit logging, and security alert helpers for <see cref="Verify2FACommandHandler"/>.
/// </summary>
public sealed partial class Verify2FACommandHandler
{
    private async Task RecordFailed2FAAttemptAsync(
        DomainUser user,
        string failureReason,
        CancellationToken ct
    )
    {
        var maxAttempts = Math.Max(1, _securityOptions.MaxFailedAttempts);
        var lockoutMinutes = Math.Max(1, _securityOptions.LockoutMinutes);
        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(user.TenantId, ct);
            if (policy.Lockout.MaxAttempts > 0)
                maxAttempts = policy.Lockout.MaxAttempts;
            if (policy.Lockout.LockoutMinutes > 0)
                lockoutMinutes = policy.Lockout.LockoutMinutes;
        }

        var wasLockedBefore = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
        user.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        var isLockedNow = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;

        if (isLockedNow)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.AccountLocked,
                $"User '{user.Username}' locked during 2FA after {user.FailedLoginAttempts} failed attempts",
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        await _auditService.LogLoginAttemptAsync(
            user.Username,
            false,
            true,
            isLockedNow ? "Account locked during 2FA" : failureReason,
            ct
        );

        if (isLockedNow && !wasLockedBefore && _emailSender is not null)
        {
            try
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Auth)
                    .SendTemplatedEmailAsync(
                        user.Email,
                        "SecurityAlert",
                        new Dictionary<string, string>
                        {
                            { "UserName", user.FirstName ?? user.Username },
                            {
                                "AlertReason",
                                $"Your account was temporarily locked after several failed two-factor verification attempts. "
                                    + $"It will unlock automatically in {lockoutMinutes} minutes, at {user.LockoutEnd:f} UTC."
                            },
                        },
                        ct
                    );
            }
            catch
            {
                // Lockout alerts are best-effort and must not mask the 2FA failure response.
            }
        }
    }
}
