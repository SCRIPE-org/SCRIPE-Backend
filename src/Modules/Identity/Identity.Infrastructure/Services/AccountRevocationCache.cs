using Core.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// In-memory implementation of <see cref="IAccountRevocationCache"/>, matching
/// <see cref="AdminPermissionCache"/>'s existing convention for per-request, cache-backed checks
/// in this codebase. The entry TTL is generous relative to any realistic access-token lifetime —
/// once a marked entry expires, every token that predated the mark has also naturally expired via
/// ordinary JWT lifetime validation, so the cache entry is redundant by then, not unsafe to drop.
/// </summary>
public sealed class AccountRevocationCache : IAccountRevocationCache
{
    private static readonly TimeSpan EntryLifetime = TimeSpan.FromHours(24);

    private readonly IMemoryCache _cache;

    public AccountRevocationCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    private static string Key(Guid accountId) => $"account-revocation:{accountId}";

    public void MarkRevoked(Guid accountId)
    {
        _cache.Set(Key(accountId), DateTime.UtcNow, EntryLifetime);
    }

    public bool IsTokenRevoked(Guid accountId, DateTime tokenIssuedAtUtc)
    {
        if (!_cache.TryGetValue(Key(accountId), out DateTime revokedAtUtc))
        {
            return false;
        }

        return revokedAtUtc >= tokenIssuedAtUtc;
    }
}
