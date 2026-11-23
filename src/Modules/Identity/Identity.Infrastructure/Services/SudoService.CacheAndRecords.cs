using System.Security.Cryptography;
using System.Text;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cache key builders, WebAuthn challenge eviction helpers, and internal serialization records for
/// <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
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
