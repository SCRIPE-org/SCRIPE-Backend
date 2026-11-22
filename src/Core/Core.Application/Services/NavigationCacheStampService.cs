using Core.Application.Abstractions;

namespace Core.Application.Services;

/// <summary>
/// Default <see cref="INavigationCacheStampService"/> backed by <see cref="ICacheService"/>
/// (<c>GetLongAsync</c> / atomic <c>SetMaxAsync</c>) for single-node MemoryCache and multi-node Redis parity.
/// </summary>
public sealed class NavigationCacheStampService : INavigationCacheStampService
{
    private const string GlobalKey = "nav:v:g";
    private static readonly TimeSpan StampTtl = TimeSpan.FromHours(24);

    private readonly ICacheService _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="NavigationCacheStampService"/>.
    /// </summary>
    public NavigationCacheStampService(ICacheService cache)
    {
        _cache = cache;
    }

    /// <summary>Gets the cache key for a user's navigation version stamp.</summary>
    public static string UserKey(Guid userId) => $"nav:v:u:{userId:N}";

    /// <summary>Gets the cache key for a tenant's navigation version stamp.</summary>
    public static string TenantKey(Guid tenantId) => $"nav:v:t:{tenantId:N}";

    /// <inheritdoc />
    public async Task<string> GetStampTokenAsync(
        Guid? userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var globalStamp = await _cache.GetLongAsync(GlobalKey, ct) ?? 0L;
        var tenantStamp = tenantId.HasValue
            ? await _cache.GetLongAsync(TenantKey(tenantId.Value), ct) ?? 0L
            : 0L;
        var userStamp = userId.HasValue
            ? await _cache.GetLongAsync(UserKey(userId.Value), ct) ?? 0L
            : 0L;

        return $"{globalStamp}.{tenantStamp}.{userStamp}";
    }

    /// <inheritdoc />
    public Task BumpUserAsync(Guid userId, CancellationToken ct = default) =>
        userId == Guid.Empty ? Task.CompletedTask : BumpKeyAsync(UserKey(userId), ct);

    /// <inheritdoc />
    public Task BumpTenantAsync(Guid tenantId, CancellationToken ct = default) =>
        tenantId == Guid.Empty ? Task.CompletedTask : BumpKeyAsync(TenantKey(tenantId), ct);

    /// <inheritdoc />
    public Task BumpGlobalAsync(CancellationToken ct = default) => BumpKeyAsync(GlobalKey, ct);

    private async Task BumpKeyAsync(string key, CancellationToken ct)
    {
        var current = await _cache.GetLongAsync(key, ct) ?? 0L;
        // Keep values within IEEE-754 53-bit integer precision (~9e15) for Redis Lua tonumber() safety.
        var candidate = Math.Max(current + 1L, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        await _cache.SetMaxAsync(key, candidate, StampTtl, ct);
    }
}
