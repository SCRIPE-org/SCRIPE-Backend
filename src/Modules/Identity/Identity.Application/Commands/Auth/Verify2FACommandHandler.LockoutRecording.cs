using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Lockout policy evaluation, audit logging, and security alert helpers for <see cref="Verify2FACommandHandler"/>.
/// </summary>
public sealed partial class Verify2FACommandHandler
{
    private async Task RecordFailed2FAAttemptAsync(
        AdminEntity admin,
        string failureReason,
        CancellationToken ct
    )
    {
        var maxAttempts = Math.Max(1, _securityOptions.MaxFailedAttempts);
        var lockoutMinutes = Math.Max(1, _securityOptions.LockoutMinutes);
        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(admin.TenantId, ct);
            if (policy.Lockout.MaxAttempts > 0)
                maxAttempts = policy.Lockout.MaxAttempts;
            if (policy.Lockout.LockoutMinutes > 0)
                lockoutMinutes = policy.Lockout.LockoutMinutes;
        }

        var wasLockedBefore = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
        admin.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        var isLockedNow = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;

        if (isLockedNow)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.AccountLocked,
                $"Admin '{admin.Username}' locked during 2FA after {admin.FailedLoginAttempts} failed attempts",
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        await _auditService.LogLoginAttemptAsync(
            admin.Username,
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
                        admin.Email,
                        "SecurityAlert",
                        new Dictionary<string, string>
                        {
                            { "UserName", admin.FirstName ?? admin.Username },
                            {
                                "AlertReason",
                                $"Your account was temporarily locked after several failed two-factor verification attempts. "
                                    + $"It will unlock automatically in {lockoutMinutes} minutes, at {admin.LockoutEnd:f} UTC."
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
