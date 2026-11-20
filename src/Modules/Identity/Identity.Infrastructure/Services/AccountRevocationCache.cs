using Core.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Stores revocation cutoffs through the configured cache provider. Production Redis makes the
/// cutoff visible to every API replica; atomic max updates preserve the newest cutoff.
/// </summary>
public sealed class AccountRevocationCache : IAccountRevocationCache
{
    private readonly ICacheService _cache;
    private readonly TimeSpan _entryLifetime;

    /// <summary>
    /// Initializes a new instance of <see cref="AccountRevocationCache"/>.
    /// </summary>
    public AccountRevocationCache(ICacheService cache)
    {
        _cache = cache;
        // Refresh tokens can live for seven days and can mint a new access token. Retain the
        // account cutoff beyond that window so a child token missed by a concurrent DB revoke
        // cannot become usable when a short JWT-only cache entry expires.
        _entryLifetime = TimeSpan.FromDays(8);
    }

    private static string Key(Guid accountId) => $"account-revocation:{accountId}";

    /// <inheritdoc />
    public async Task MarkRevokedAsync(Guid accountId, CancellationToken ct = default)
    {
        await MarkRevokedAtAsync(accountId, DateTime.UtcNow, ct);
    }

    /// <inheritdoc />
    public async Task MarkRevokedAtAsync(
        Guid accountId,
        DateTime revokedAtUtc,
        CancellationToken ct = default
    )
    {
        var utcCutoff = DateTime.SpecifyKind(revokedAtUtc, DateTimeKind.Utc);
        await _cache.SetMaxAsync(
            Key(accountId),
            new DateTimeOffset(utcCutoff).ToUnixTimeMilliseconds(),
            _entryLifetime,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<bool> IsTokenRevokedAsync(
        Guid accountId,
        DateTime tokenIssuedAtUtc,
        CancellationToken ct = default
    )
    {
        var revokedAt = await _cache.GetLongAsync(Key(accountId), ct);
        return revokedAt.HasValue
            && revokedAt.Value >= new DateTimeOffset(tokenIssuedAtUtc).ToUnixTimeMilliseconds();
    }
}
