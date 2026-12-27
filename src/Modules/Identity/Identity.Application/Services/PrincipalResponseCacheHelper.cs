using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Services;

/// <summary>
/// Maintains atomic invalidation version stamps in <see cref="IMemoryCache"/> so the 30-second
/// <c>user:principal:*</c> response cache reflects role, group, delegation, and entitlement updates immediately.
/// </summary>
public static class PrincipalResponseCacheHelper
{
    private const string GlobalVersionKey = "user:principal:ver:global";
    private static readonly object StampLock = new();

    private static string UserVersionKey(Guid userId) => $"user:principal:ver:{userId}";

    /// <summary>
    /// Reads the current <c>(GlobalVersion, UserVersion)</c> cache stamp for <paramref name="userId"/>.
    /// </summary>
    public static (long GlobalVersion, long UserVersion) GetStamp(
        IMemoryCache? cache,
        Guid userId
    )
    {
        if (cache is null)
        {
            return (0L, 0L);
        }

        lock (StampLock)
        {
            var globalVer = cache.TryGetValue(GlobalVersionKey, out long g) ? g : 0L;
            var userVer = cache.TryGetValue(UserVersionKey(userId), out long a) ? a : 0L;
            return (globalVer, userVer);
        }
    }

    /// <summary>
    /// Bumps the principal response cache stamp for a specific operator.
    /// </summary>
    public static void InvalidateUser(IMemoryCache? cache, Guid userId)
    {
        if (cache is null || userId == Guid.Empty)
        {
            return;
        }

        lock (StampLock)
        {
            var key = UserVersionKey(userId);
            var next = (cache.TryGetValue(key, out long current) ? current : 0L) + 1L;
            cache.Set(key, next, TimeSpan.FromDays(1));
        }
    }

    /// <summary>
    /// Bumps the global principal response cache stamp for all operators (role/feature/edition mutations).
    /// </summary>
    public static void InvalidateAll(IMemoryCache? cache)
    {
        if (cache is null)
        {
            return;
        }

        lock (StampLock)
        {
            var next = (cache.TryGetValue(GlobalVersionKey, out long current) ? current : 0L) + 1L;
            cache.Set(GlobalVersionKey, next, TimeSpan.FromDays(1));
        }
    }
}
