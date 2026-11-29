using Core.Application.Abstractions;

namespace Core.Application.Services;

/// <summary>
/// Default <see cref="IOperationalScopeCacheStampService"/> backed by <see cref="ICacheService"/>
/// (<c>GetLongAsync</c> / atomic <c>SetMaxAsync</c>) for MemoryCache and Redis multi-node parity.
/// </summary>
public sealed class OperationalScopeCacheStampService : IOperationalScopeCacheStampService
{
    private static readonly TimeSpan StampTtl = TimeSpan.FromHours(24);
    private readonly ICacheService _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="OperationalScopeCacheStampService"/>.
    /// </summary>
    public OperationalScopeCacheStampService(ICacheService cache)
    {
        _cache = cache;
    }

    /// <summary>Builds the deterministic cache stamp key for an administrator within a tenant.</summary>
    public static string StampKey(Guid tenantId, Guid adminId) =>
        $"opscope:v:{tenantId:N}:{adminId:N}";

    /// <inheritdoc />
    public async Task<long> GetStampAsync(
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (
            !adminId.HasValue
            || adminId.Value == Guid.Empty
            || !tenantId.HasValue
            || tenantId.Value == Guid.Empty
        )
        {
            return 0L;
        }

        return await _cache.GetLongAsync(StampKey(tenantId.Value, adminId.Value), ct) ?? 0L;
    }

    /// <inheritdoc />
    public async Task BumpAsync(Guid adminId, Guid tenantId, CancellationToken ct = default)
    {
        if (adminId == Guid.Empty || tenantId == Guid.Empty)
        {
            return;
        }

        var key = StampKey(tenantId, adminId);
        var current = await _cache.GetLongAsync(key, ct) ?? 0L;
        var candidate = Math.Max(current + 1L, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        await _cache.SetMaxAsync(key, candidate, StampTtl, ct);
    }
}
