using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;
using UserEntity = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared helper that resolves tenant lockout thresholds from <see cref="ISecurityPolicyService"/>,
/// increments failed-attempt counters, persists lockout state, and records security/login audits.
/// </summary>
internal static class AccountLockoutRecordingHelper
{
    private const int DefaultMaxAttempts = 5;
    private const int DefaultLockoutMinutes = 15;

    public static async Task RecordAdminFailureAsync(
        AdminEntity admin,
        Guid? policyTenantId,
        string reason,
        ISecurityPolicyService? securityPolicyService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService? auditService,
        int fallbackMaxAttempts = DefaultMaxAttempts,
        int fallbackLockoutMinutes = DefaultLockoutMinutes,
        CancellationToken ct = default
    )
    {
        var (maxAttempts, lockoutMinutes) = await ResolveLockoutThresholdsAsync(
            policyTenantId,
            securityPolicyService,
            fallbackMaxAttempts,
            fallbackLockoutMinutes,
            ct
        );

        var wasLocked = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
        admin.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        await unitOfWork.SaveChangesAsync(ct);

        if (auditService is not null)
        {
            var isLockedNow = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
            if (isLockedNow && !wasLocked)
            {
                await auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"Admin '{admin.Username}' locked after {admin.FailedLoginAttempts} failed verification attempts",
                    ct
                );
            }

            await auditService.LogLoginAttemptAsync(
                admin.Username,
                isSuccess: false,
                isAdmin: true,
                errorMessage: isLockedNow ? "Account locked" : reason,
                ct: ct
            );
        }
    }

    public static async Task RecordUserFailureAsync(
        UserEntity user,
        string reason,
        ISecurityPolicyService? securityPolicyService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService? auditService,
        int fallbackMaxAttempts = DefaultMaxAttempts,
        int fallbackLockoutMinutes = DefaultLockoutMinutes,
        CancellationToken ct = default
    )
    {
        var policyTenantId = user.TenantId != Guid.Empty ? user.TenantId : (Guid?)null;
        var (maxAttempts, lockoutMinutes) = await ResolveLockoutThresholdsAsync(
            policyTenantId,
            securityPolicyService,
            fallbackMaxAttempts,
            fallbackLockoutMinutes,
            ct
        );

        var wasLocked = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
        user.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        await unitOfWork.SaveChangesAsync(ct);

        if (auditService is not null)
        {
            var isLockedNow = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            if (isLockedNow && !wasLocked)
            {
                await auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"User '{user.Username}' locked after {user.FailedLoginAttempts} failed verification attempts",
                    ct
                );
            }

            await auditService.LogLoginAttemptAsync(
                user.Username,
                isSuccess: false,
                isAdmin: false,
                errorMessage: isLockedNow ? "Account locked" : reason,
                ct: ct
            );
        }
    }

    private static async Task<(int MaxAttempts, int LockoutMinutes)> ResolveLockoutThresholdsAsync(
        Guid? tenantId,
        ISecurityPolicyService? securityPolicyService,
        int fallbackMaxAttempts,
        int fallbackLockoutMinutes,
        CancellationToken ct
    )
    {
        var maxAttempts = Math.Max(1, fallbackMaxAttempts);
        var lockoutMinutes = Math.Max(1, fallbackLockoutMinutes);
        if (securityPolicyService is not null)
        {
            var policy = await securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
            if (policy.Lockout.MaxAttempts > 0)
            {
                maxAttempts = policy.Lockout.MaxAttempts;
            }

            if (policy.Lockout.LockoutMinutes > 0)
            {
                lockoutMinutes = policy.Lockout.LockoutMinutes;
            }
        }

        return (maxAttempts, lockoutMinutes);
    }
}
