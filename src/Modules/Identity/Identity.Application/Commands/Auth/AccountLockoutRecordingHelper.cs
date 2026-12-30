using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared helper that resolves tenant lockout thresholds from <see cref="ISecurityPolicyService"/>,
/// increments failed-attempt counters, persists lockout state, and records security/login audits.
/// </summary>
internal static class AccountLockoutRecordingHelper
{
    private const int DefaultMaxAttempts = 5;
    private const int DefaultLockoutMinutes = 15;

    public static string FormatAccountLockedMessage(
        ILocalizer localizer,
        DateTime? lockoutEndUtc,
        int fallbackMinutes = DefaultLockoutMinutes
    )
    {
        var minutes = fallbackMinutes > 0 ? fallbackMinutes : DefaultLockoutMinutes;
        if (lockoutEndUtc.HasValue)
        {
            var remaining = lockoutEndUtc.Value - DateTime.UtcNow;
            if (remaining > TimeSpan.Zero)
                minutes = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
        }

        var formatted = localizer["auth.accountLocked", new { minutes }];
        if (!string.IsNullOrWhiteSpace(formatted))
            return formatted;

        var fallback = localizer["auth.accountLocked"];
        if (!string.IsNullOrWhiteSpace(fallback))
            return fallback.Replace("{minutes}", minutes.ToString(), StringComparison.Ordinal);

        return $"Account is locked due to multiple failed login attempts. Please try again after {minutes} minutes";
    }

    public static async Task RecordUserFailureAsync(
        DomainUser user,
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
                isOperationalUser: true,
                errorMessage: isLockedNow ? "Account locked" : reason,
                ct: ct
            );
        }
    }

    public static async Task RecordCustomerAccountFailureAsync(
        CustomerAccountEntity customerAccount,
        string reason,
        ISecurityPolicyService? securityPolicyService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService? auditService,
        int fallbackMaxAttempts = DefaultMaxAttempts,
        int fallbackLockoutMinutes = DefaultLockoutMinutes,
        CancellationToken ct = default
    )
    {
        var policyTenantId =
            customerAccount.TenantId != Guid.Empty ? customerAccount.TenantId : (Guid?)null;
        var (maxAttempts, lockoutMinutes) = await ResolveLockoutThresholdsAsync(
            policyTenantId,
            securityPolicyService,
            fallbackMaxAttempts,
            fallbackLockoutMinutes,
            ct
        );

        var wasLocked =
            customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow;
        customerAccount.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        await unitOfWork.SaveChangesAsync(ct);

        if (auditService is not null)
        {
            var isLockedNow =
                customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow;
            if (isLockedNow && !wasLocked)
            {
                await auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"Customer account '{customerAccount.Username}' locked after {customerAccount.FailedLoginAttempts} failed verification attempts",
                    ct
                );
            }

            await auditService.LogLoginAttemptAsync(
                customerAccount.Username,
                isSuccess: false,
                isOperationalUser: false,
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
