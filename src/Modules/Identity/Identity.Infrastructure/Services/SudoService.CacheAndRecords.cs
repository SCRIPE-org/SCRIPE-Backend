using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cache key builders, WebAuthn challenge eviction helpers, and internal serialization records for
/// <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    private static bool IsAdminUnavailableForSudo([NotNullWhen(false)] global::Identity.Domain.Entities.User? admin) =>
        admin is null
        || admin.IsDeleted
        || !admin.IsActive
        || (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow);

    /// <inheritdoc />
    public async Task LockSessionAsync(
        Guid adminId,
        string sessionId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            await LockAsync(adminId, ct);
            return;
        }

        var sessionKey = BuildSessionKey(adminId, ComputeSha256Hex(sessionId));
        var existingJti = await _distributedCache.GetStringAsync(sessionKey, ct);
        await _distributedCache.RemoveAsync(sessionKey, ct);
        if (!string.IsNullOrWhiteSpace(existingJti))
            await _distributedCache.RemoveAsync(BuildTicketKey(existingJti), ct);

        await _auditService.LogSecurityEventAsync(
            "SudoLocked",
            $"AdminId={adminId}; SessionBound=true; ExplicitSession=true",
            ct
        );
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
