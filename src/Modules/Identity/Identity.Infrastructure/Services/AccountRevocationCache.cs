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
    public async Task<DateTimeOffset> MarkRevokedAsync(
        Guid accountId,
        CancellationToken ct = default
    )
    {
        return await MarkRevokedAtInternalAsync(accountId, DateTime.UtcNow, ct);
    }

    /// <inheritdoc />
    public async Task MarkRevokedAtAsync(
        Guid accountId,
        DateTime revokedAtUtc,
        CancellationToken ct = default
    )
    {
        await MarkRevokedAtInternalAsync(accountId, revokedAtUtc, ct);
    }

    private async Task<DateTimeOffset> MarkRevokedAtInternalAsync(
        Guid accountId,
        DateTime revokedAtUtc,
        CancellationToken ct
    )
    {
        var utcCutoff = DateTime.SpecifyKind(revokedAtUtc, DateTimeKind.Utc);
        var persistedMs = await _cache.SetMaxAsync(
            Key(accountId),
            new DateTimeOffset(utcCutoff).ToUnixTimeMilliseconds(),
            _entryLifetime,
            ct
        );
        return DateTimeOffset.FromUnixTimeMilliseconds(persistedMs);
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

    /// <inheritdoc />
    public async Task MarkJtiRevokedAsync(
        string jti,
        TimeSpan lifetime,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        var effectiveLifetime = lifetime > TimeSpan.Zero ? lifetime : TimeSpan.FromMinutes(30);
        await _cache.SetAsync($"token-jti-revoked:{jti}", "1", effectiveLifetime, ct);
    }

    /// <inheritdoc />
    public async Task<bool> IsJtiRevokedAsync(string jti, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return false;
        }

        return await _cache.ExistsAsync($"token-jti-revoked:{jti}", ct);
    }

    /// <inheritdoc />
    public async Task BindSessionJtiAsync(
        Guid refreshTokenId,
        string jti,
        TimeSpan lifetime,
        CancellationToken ct = default
    )
    {
        if (refreshTokenId == Guid.Empty || string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        var effectiveLifetime = lifetime > TimeSpan.Zero ? lifetime : TimeSpan.FromMinutes(30);
        await _cache.SetAsync($"session-jti:{refreshTokenId:N}", jti, effectiveLifetime, ct);
    }

    /// <inheritdoc />
    public Task<string?> GetSessionJtiAsync(Guid refreshTokenId, CancellationToken ct = default)
    {
        if (refreshTokenId == Guid.Empty)
        {
            return Task.FromResult<string?>(null);
        }

        return _cache.GetAsync<string>($"session-jti:{refreshTokenId:N}", ct);
    }
}
