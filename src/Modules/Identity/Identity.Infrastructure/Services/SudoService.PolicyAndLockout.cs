using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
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
    public async Task<Result> EnsureNotLockedOutAsync(Guid adminId, CancellationToken ct = default)
    {
        var lockedUntilRaw = await _distributedCache.GetStringAsync(BuildLockoutKey(adminId), ct);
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
                $"Sudo verification is temporarily locked until {lockedUntilUtc:O} after repeated failed attempts."
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> RecordFailedAttemptAsync(
        Guid adminId,
        string method,
        CancellationToken ct = default
    )
    {
        var failKey = BuildFailureCounterKey(adminId);
        var currentRaw = await _distributedCache.GetStringAsync(failKey, ct);
        var count = int.TryParse(currentRaw, out var parsed) ? parsed + 1 : 1;

        await _distributedCache.SetStringAsync(
            failKey,
            count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = LockoutWindow },
            ct
        );

        await _auditService.LogSecurityEventAsync(
            "SudoVerificationFailed",
            $"AdminId={adminId}; Method={method}; FailureCount={count}",
            ct
        );

        if (count >= MaxFailedAttempts)
        {
            var lockUntil = DateTime.UtcNow.Add(LockoutWindow);
            await _distributedCache.SetStringAsync(
                BuildLockoutKey(adminId),
                lockUntil.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = LockoutWindow,
                },
                ct
            );

            await _auditService.LogSecurityEventAsync(
                "SudoBruteForceLockout",
                $"AdminId={adminId}; Method={method}; LockedUntilUtc={lockUntil:O}",
                ct
            );

            return Error.Forbidden(
                "Identity.SudoBruteForceLocked",
                $"Too many failed Sudo verification attempts. Verification locked until {lockUntil:O}."
            );
        }

        return Error.Unauthorized(
            "Identity.SudoVerificationFailed",
            "Sudo step-up verification failed. Check your credential and try again."
        );
    }

    /// <inheritdoc />
    public async Task ResetFailedAttemptsAsync(Guid adminId, CancellationToken ct = default)
    {
        await _distributedCache.RemoveAsync(BuildFailureCounterKey(adminId), ct);
        await _distributedCache.RemoveAsync(BuildLockoutKey(adminId), ct);
    }

    private async Task<FactorPolicyEvaluation> EvaluateFactorPolicyAsync(
        Admin admin,
        CancellationToken ct
    )
    {
        var passkeys = await _passkeyRepository.GetByAdminIdAsync(admin.Id, ct);
        var hasPasskey = passkeys.Any(p => !p.IsDeleted);
        var hasTotp = admin.IsTwoFactorEnabled && !string.IsNullOrWhiteSpace(admin.TwoFactorSecret);
        var tenantRequires2Fa = await GetTenantRequires2FaAsync(admin.TenantId, ct);

        if (hasPasskey && (admin.IsSuperAdmin || admin.IsProtected || !hasTotp))
        {
            return new FactorPolicyEvaluation(
                PolicyPasskeyRequired,
                new[] { "passkey" },
                AllowsPasswordFallback: false
            );
        }

        if (admin.IsSuperAdmin || admin.IsProtected || tenantRequires2Fa || hasTotp || hasPasskey)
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
        // enrolled yet, preventing an empty-method Sudo deadlock for SuperAdmins or protected accounts.
        return new FactorPolicyEvaluation(
            PolicyStandard,
            new[] { "password" },
            AllowsPasswordFallback: true
        );
    }

    private async Task<bool> GetTenantRequires2FaAsync(Guid? tenantId, CancellationToken ct)
    {
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return false;
        }

        var tenant = await _tenantRepository.GetByIdAsync(
            tenantId.Value,
            ["Settings", "ParentTenant.Settings"],
            ct
        );

        return tenant?.Settings?.Require2FA ?? tenant?.ParentTenant?.Settings?.Require2FA ?? false;
    }

    private async Task EvictSudoChallengeCacheAsync(
        string b64Url,
        string padded,
        string raw,
        string challengeToken,
        CancellationToken ct
    )
    {
        foreach (
            var variant in new[] { b64Url, padded, raw }
                .Where(static s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.Ordinal)
        )
        {
            await _distributedCache.RemoveAsync(BuildSudoChallengeKey(variant), ct);
        }

        if (!string.IsNullOrWhiteSpace(challengeToken))
        {
            await _distributedCache.RemoveAsync(BuildSudoChallengeTokenKey(challengeToken), ct);
        }
    }

    private static string? NormalizeOrigin(string? origin) =>
        string.IsNullOrWhiteSpace(origin) ? null : origin.Trim().TrimEnd('/').ToLowerInvariant();

    private static string ComputeSha256Hex(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    private static string BuildTicketKey(string jti) => $"{TicketCachePrefix}{jti}";

    private static string BuildSessionKey(Guid adminId, string sessionHash) =>
        $"{SessionCachePrefix}{adminId:N}:{sessionHash}";

    private static string BuildFailureCounterKey(Guid adminId) =>
        $"{FailureCounterPrefix}{adminId:N}";

    private static string BuildLockoutKey(Guid adminId) => $"{LockoutPrefix}{adminId:N}";

    private static string BuildSudoChallengeKey(string challenge) =>
        $"webauthn:challenge:sudo:{challenge}";

    private static string BuildSudoChallengeTokenKey(string token) =>
        $"webauthn:token:sudo:{token}";

    private sealed record FactorPolicyEvaluation(
        string MandatoryFactorPolicy,
        IReadOnlyList<string> AvailableMethods,
        bool AllowsPasswordFallback
    );

    private sealed record SudoTicketPayload(
        string TicketJti,
        Guid AdminId,
        string SessionHash,
        string MethodUsed,
        long IssuedAtUnix,
        long ExpiresAtUnix
    )
    {
        public DateTime ExpiresAtUtc =>
            DateTimeOffset.FromUnixTimeSeconds(ExpiresAtUnix).UtcDateTime;
    }

    private sealed record SudoTicketCacheRecord(
        string TicketJti,
        Guid AdminId,
        string SessionHash,
        string MethodUsed,
        string TokenSha256,
        DateTime IssuedAtUtc,
        DateTime ExpiresAtUtc
    );

    private sealed record SudoChallengeCacheRecord(
        Guid AdminId,
        Guid ChallengeId,
        string CeremonyType,
        DateTime ExpiresAtUtc,
        string? Origin,
        string ChallengeToken
    );
}
