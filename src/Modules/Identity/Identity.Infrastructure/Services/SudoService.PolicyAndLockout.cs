using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Brute-force lockout tracking and anti-downgrade factor policy evaluation for
/// <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    /// <inheritdoc />
    public async Task<Result> EnsureNotLockedOutAsync(Guid userId, CancellationToken ct = default)
    {
        var lockedUntilRaw = await _distributedCache.GetStringAsync(BuildLockoutKey(userId), ct);
        if (
            !string.IsNullOrWhiteSpace(lockedUntilRaw)
            && DateTime.TryParse(
                lockedUntilRaw,
                null,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out var lockedUntilUtc
            )
            && lockedUntilUtc > DateTime.UtcNow
        )
        {
            return Error.Forbidden(
                "Identity.SudoBruteForceLocked",
                L(
                    "sudo.bruteForceLockedUntil",
                    new { lockedUntil = lockedUntilUtc.ToString("O") },
                    $"Sudo verification is temporarily locked until {lockedUntilUtc:O} after repeated failed attempts."
                )
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> RecordFailedAttemptAsync(
        Guid userId,
        string method,
        CancellationToken ct = default
    )
    {
        Guid? ownerTenantId = null;
        if (_securityPolicyService is not null)
        {
            var user = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(userId, ct)
                ?? await _userRepository.GetWithRolesAsync(userId, ct);
            ownerTenantId = user?.TenantId;
        }

        return await RecordFailedAttemptInternalAsync(userId, ownerTenantId, method, ct);
    }

    private async Task<Result> RecordFailedAttemptInternalAsync(
        Guid userId,
        Guid? tenantId,
        string method,
        CancellationToken ct
    )
    {
        var maxAttempts = MaxFailedAttempts;
        var lockoutWindow = LockoutWindow;
        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
            if (policy.Lockout.MaxAttempts > 0)
            {
                maxAttempts = policy.Lockout.MaxAttempts;
            }

            if (policy.Lockout.LockoutMinutes > 0)
            {
                lockoutWindow = TimeSpan.FromMinutes(policy.Lockout.LockoutMinutes);
            }
        }

        var localGate = FailureLockByUser.GetOrAdd(userId, static _ => new SemaphoreSlim(1, 1));
        await localGate.WaitAsync(ct);
        try
        {
            await using var lockHandle = _distributedLock is not null
                ? await _distributedLock.AcquireAsync(
                    $"sudo:fail-lock:{userId:N}",
                    TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(5),
                    ct
                )
                : null;

            var failKey = BuildFailureCounterKey(userId);
            var currentRaw = await _distributedCache.GetStringAsync(failKey, ct);
            var count = int.TryParse(currentRaw, out var parsed) ? parsed + 1 : 1;

            await _distributedCache.SetStringAsync(
                failKey,
                count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = lockoutWindow,
                },
                ct
            );

            await _auditService.LogSecurityEventAsync(
                "SudoVerificationFailed",
                $"UserId={userId}; Method={method}; FailureCount={count}",
                ct
            );

            if (count >= maxAttempts)
            {
                var lockUntil = DateTime.UtcNow.Add(lockoutWindow);
                await _distributedCache.SetStringAsync(
                    BuildLockoutKey(userId),
                    lockUntil.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = lockoutWindow,
                    },
                    ct
                );

                await _auditService.LogSecurityEventAsync(
                    "SudoBruteForceLockout",
                    $"UserId={userId}; Method={method}; LockedUntilUtc={lockUntil:O}",
                    ct
                );

                return Error.Forbidden(
                    "Identity.SudoBruteForceLocked",
                    L(
                        "sudo.tooManyFailedAttemptsLocked",
                        new { lockedUntil = lockUntil.ToString("O") },
                        $"Too many failed Sudo verification attempts. Verification locked until {lockUntil:O}."
                    )
                );
            }

            return Error.Unauthorized(
                "Identity.SudoVerificationFailed",
                L(
                    "sudo.verificationFailed",
                    "Sudo step-up verification failed. Check your credential and try again."
                )
            );
        }
        finally
        {
            localGate.Release();
        }
    }

    /// <inheritdoc />
    public async Task ResetFailedAttemptsAsync(Guid userId, CancellationToken ct = default)
    {
        await _distributedCache.RemoveAsync(BuildFailureCounterKey(userId), ct);
        await _distributedCache.RemoveAsync(BuildLockoutKey(userId), ct);
    }

    private async Task<FactorPolicyEvaluation> EvaluateFactorPolicyAsync(
        global::Identity.Domain.Entities.User user,
        CancellationToken ct
    )
    {
        var passkeys = await _passkeyRepository.GetByUserIdAsync(user.Id, ct);
        var hasPasskey = passkeys.Any(p => !p.IsDeleted);
        var hasTotp = user.IsTwoFactorEnabled && !string.IsNullOrWhiteSpace(user.TwoFactorSecret);
        var tenantRequires2Fa = await GetTenantRequires2FaAsync(user.TenantId, ct);

        if (hasPasskey && (user.IsSuperUser || user.IsProtected || !hasTotp))
        {
            return new FactorPolicyEvaluation(
                PolicyPasskeyRequired,
                new[] { "passkey" },
                AllowsPasswordFallback: false
            );
        }

        if (user.IsSuperUser || user.IsProtected || tenantRequires2Fa || hasTotp || hasPasskey)
        {
            var strongMethods = new List<string>(2);
            if (hasPasskey)
                strongMethods.Add("passkey");
            if (hasTotp)
                strongMethods.Add("totp");

            if (strongMethods.Count > 0)
            {
                return new FactorPolicyEvaluation(
                    PolicyTwoFactorRequired,
                    strongMethods,
                    AllowsPasswordFallback: false
                );
            }
        }

        // Fallback to standard password verification when no strong factor (Passkey or TOTP) is
        // enrolled yet, preventing an empty-method Sudo deadlock for SuperUsers or protected accounts.
        return new FactorPolicyEvaluation(
            PolicyStandard,
            new[] { "password" },
            AllowsPasswordFallback: true
        );
    }

    private async Task<bool> GetTenantRequires2FaAsync(Guid? tenantId, CancellationToken ct)
    {
        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
            return policy.Mfa.Require2FA;
        }

        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return false;
        }

        const int maxHierarchyDepth = 10;
        var visited = new HashSet<Guid>();
        Guid? cursorId = tenantId;

        for (var depth = 0; depth < maxHierarchyDepth && cursorId.HasValue; depth++)
        {
            if (cursorId.Value == Guid.Empty || !visited.Add(cursorId.Value))
            {
                break;
            }

            var tenant = await _tenantRepository.GetByIdAsync(
                cursorId.Value,
                ["Settings", "ParentTenant.Settings"],
                ct
            );
            if (tenant is null)
            {
                return false;
            }

            if (tenant.Settings is not null)
            {
                return tenant.Settings.Require2FA;
            }

            if (tenant.ParentTenant?.Settings is not null)
            {
                return tenant.ParentTenant.Settings.Require2FA;
            }

            cursorId = tenant.ParentTenant?.ParentTenantId ?? tenant.ParentTenantId;
        }

        return false;
    }
}
