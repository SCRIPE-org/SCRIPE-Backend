using System.Security.Cryptography;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Shared replay-safe challenge store coordinating single-use atomic DB consumption
/// and 5-minute <see cref="IDistributedCache"/> / <see cref="IMemoryCache"/> challenge storage.
/// </summary>
internal static class PasskeyChallengeStore
{
    internal static readonly TimeSpan ChallengeTtl = TimeSpan.FromMinutes(5);

    internal static async Task<string> StoreAsync(
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        Guid? adminId,
        byte[] challengeBytes,
        string ceremonyType,
        string? origin,
        string? optionsJson,
        string? attachmentMode,
        IDistributedCache? distributedCache,
        IMemoryCache? memoryCache,
        CancellationToken ct,
        TimeSpan? challengeTtl = null
    )
    {
        var effectiveTtl =
            challengeTtl.HasValue && challengeTtl.Value > TimeSpan.Zero
                ? challengeTtl.Value
                : ChallengeTtl;
        var b64Url = WebAuthnChallengeHelper.ToBase64Url(challengeBytes);
        var stdBase64 = Convert.ToBase64String(challengeBytes);
        var challengeToken = WebAuthnChallengeHelper.ToBase64Url(
            RandomNumberGenerator.GetBytes(32)
        );
        var challengeId = Guid.NewGuid();
        var expiresAt = DateTime.UtcNow.Add(effectiveTtl);

        var entity = new WebAuthnChallenge
        {
            Id = challengeId,
            Challenge = b64Url,
            ChallengeToken = challengeToken,
            AdminId = adminId,
            CeremonyType = ceremonyType,
            ExpiresAt = expiresAt,
            IsUsed = false,
            Origin = NormalizeOrigin(origin),
            OptionsJson = optionsJson,
        };

        await challengeRepository.AddAsync(entity, ct);
        await unitOfWork.SaveChangesAsync(ct);

        var cacheRecord = new CachedWebAuthnChallenge(
            AdminId: adminId,
            ChallengeBytes: challengeBytes,
            CeremonyType: ceremonyType,
            ExpiresAt: expiresAt,
            ChallengeId: challengeId,
            OptionsJson: optionsJson,
            Origin: entity.Origin,
            AttachmentMode: attachmentMode,
            ChallengeToken: challengeToken
        );

        if (distributedCache is not null)
        {
            var payload = JsonSerializer.Serialize(cacheRecord);
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = effectiveTtl,
            };
            await distributedCache.SetStringAsync(
                BuildDistributedKey(ceremonyType, b64Url),
                payload,
                options,
                ct
            );
            await distributedCache.SetStringAsync(
                BuildTokenKey(ceremonyType, challengeToken),
                payload,
                options,
                ct
            );
        }

        if (memoryCache is not null)
        {
            memoryCache.Set($"passkey_challenge:{b64Url}", cacheRecord, effectiveTtl);
            memoryCache.Set($"passkey_challenge:{stdBase64}", cacheRecord, effectiveTtl);
        }

        return challengeToken;
    }

    internal static async Task<WebAuthnChallenge?> ConsumeAtomicallyAsync(
        IWebAuthnChallengeRepository challengeRepository,
        string clientDataJsonBase64,
        string ceremonyType,
        Guid? expectedAdminId,
        string? challengeToken,
        IDistributedCache? distributedCache,
        IMemoryCache? memoryCache,
        CancellationToken ct
    )
    {
        var rawChallenge =
            WebAuthnChallengeHelper.GetRawChallengeFromClientDataJson(clientDataJsonBase64)
            ?? WebAuthnChallengeHelper.GetChallengeFromClientDataJson(clientDataJsonBase64);

        if (string.IsNullOrWhiteSpace(rawChallenge))
            return null;

        var clientOrigin = NormalizeOrigin(
            WebAuthnChallengeHelper.GetOriginFromClientDataJson(clientDataJsonBase64)
        );
        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(
            rawChallenge
        );

        var candidates = new[] { b64Url, padded, raw }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal);

        var normalizedChallengeToken = string.IsNullOrWhiteSpace(challengeToken)
            ? null
            : challengeToken.Trim();

        WebAuthnChallenge? consumed = null;
        foreach (var variant in candidates)
        {
            consumed = await challengeRepository.ConsumeAtomicallyAsync(
                variant,
                ceremonyType,
                expectedAdminId,
                clientOrigin,
                normalizedChallengeToken,
                ct
            );
            if (consumed is not null)
                break;
        }

        if (
            consumed is not null
            && !string.IsNullOrWhiteSpace(consumed.ChallengeToken)
            && !string.Equals(
                consumed.ChallengeToken.Trim(),
                normalizedChallengeToken,
                StringComparison.Ordinal
            )
        )
        {
            consumed = null;
        }

        await EvictCachesAsync(
            ceremonyType,
            b64Url,
            padded,
            raw,
            consumed?.ChallengeToken ?? normalizedChallengeToken,
            distributedCache,
            memoryCache,
            ct
        );

        return consumed;
    }

    internal static async Task EvictCachesAsync(
        string ceremonyType,
        string b64Url,
        string padded,
        string raw,
        string? challengeToken,
        IDistributedCache? distributedCache,
        IMemoryCache? memoryCache,
        CancellationToken ct
    )
    {
        if (distributedCache is not null)
        {
            foreach (var key in new[] { b64Url, padded, raw }.Distinct(StringComparer.Ordinal))
            {
                if (!string.IsNullOrWhiteSpace(key))
                    await distributedCache.RemoveAsync(BuildDistributedKey(ceremonyType, key), ct);
            }

            if (!string.IsNullOrWhiteSpace(challengeToken))
            {
                await distributedCache.RemoveAsync(
                    BuildTokenKey(ceremonyType, challengeToken.Trim()),
                    ct
                );
            }
        }

        if (memoryCache is not null)
        {
            memoryCache.Remove($"passkey_challenge:{b64Url}");
            memoryCache.Remove($"passkey_challenge:{padded}");
            memoryCache.Remove($"passkey_challenge:{raw}");
            memoryCache.Remove($"passkey_registration_challenge:{b64Url}");
            memoryCache.Remove($"passkey_registration_challenge:{padded}");
            memoryCache.Remove($"passkey_assertion_challenge:{b64Url}");
            memoryCache.Remove($"passkey_assertion_challenge:{padded}");
        }
    }

    internal static string BuildDistributedKey(string ceremonyType, string challenge) =>
        $"webauthn:challenge:{ceremonyType}:{challenge}";

    internal static string BuildTokenKey(string ceremonyType, string token) =>
        $"webauthn:token:{ceremonyType}:{token}";

    private static string? NormalizeOrigin(string? origin) =>
        string.IsNullOrWhiteSpace(origin) ? null : origin.Trim().TrimEnd('/').ToLowerInvariant();
}
