using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Services;

/// <summary>
/// Maintains atomic invalidation version stamps in <see cref="IMemoryCache"/> so the 30-second
/// <c>admin:principal:*</c> response cache reflects role, group, delegation, and entitlement updates immediately.
/// </summary>
public static class PrincipalResponseCacheHelper
{
    private const string GlobalVersionKey = "admin:principal:ver:global";
    private static readonly object StampLock = new();

    private static string AdminVersionKey(Guid adminId) => $"admin:principal:ver:{adminId}";

    /// <summary>
    /// Reads the current <c>(GlobalVersion, AdminVersion)</c> cache stamp for <paramref name="adminId"/>.
    /// </summary>
    public static (long GlobalVersion, long AdminVersion) GetStamp(
        IMemoryCache? cache,
        Guid adminId
    )
    {
        if (cache is null)
        {
            return (0L, 0L);
        }

        lock (StampLock)
        {
            var globalVer = cache.TryGetValue(GlobalVersionKey, out long g) ? g : 0L;
            var adminVer = cache.TryGetValue(AdminVersionKey(adminId), out long a) ? a : 0L;
            return (globalVer, adminVer);
        }
    }

    /// <summary>
    /// Bumps the principal response cache stamp for a specific administrator.
    /// </summary>
    public static void InvalidateAdmin(IMemoryCache? cache, Guid adminId)
    {
        if (cache is null || adminId == Guid.Empty)
        {
            return;
        }

        lock (StampLock)
        {
            var key = AdminVersionKey(adminId);
            var next = (cache.TryGetValue(key, out long current) ? current : 0L) + 1L;
            cache.Set(key, next, TimeSpan.FromDays(1));
        }
    }

    /// <summary>
    /// Bumps the global principal response cache stamp for all administrators (role/feature/edition mutations).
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
