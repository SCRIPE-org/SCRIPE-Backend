using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Identity.Infrastructure.Services;

public sealed partial class AdminPermissionCache
{
    private static readonly ConcurrentDictionary<Guid, DateTime> PendingDelegationBoundaries =
        new();

    internal static void RecordDelegationBoundary(Guid adminId, DateTime? boundaryUtc)
    {
        if (boundaryUtc is DateTime b && b > DateTime.UtcNow)
        {
            PendingDelegationBoundaries.AddOrUpdate(adminId, b, (_, existing) =>
                b < existing ? b : existing
            );
        }
    }

    private MemoryCacheEntryOptions CreateCacheOptions(DateTime? absoluteBoundaryUtc = null)
    {
        var now = DateTime.UtcNow;
        var maxExpiry = now.AddMinutes(30);
        var options = new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromMinutes(10),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
        };

        if (absoluteBoundaryUtc is DateTime boundary && boundary > now && boundary < maxExpiry)
        {
            options.AbsoluteExpirationRelativeToNow = null;
            options.AbsoluteExpiration = boundary;
            var remaining = boundary - now;
            if (remaining < TimeSpan.FromMinutes(10))
            {
                options.SlidingExpiration = remaining;
            }
        }

        lock (_evictionLock)
        {
            options.AddExpirationToken(new CancellationChangeToken(_globalEvictionSource.Token));
        }

        return options;
    }

    private void EvictLocalAdminEntries(Guid adminId)
    {
        _cache.Remove(PermissionsKey(adminId));
        _cache.Remove(RolesKey(adminId));
        _cache.Remove(RestrictedFieldsKey(adminId));
        _cache.Remove(PermissionScopesKey(adminId));
        _cache.Remove(PermissionRecordScopesKey(adminId));
        _cache.Remove(BoundGrantsKey(adminId));
        _cache.Remove(IsSystemProtectedKey(adminId));
        _cache.Remove(LocalAdminEpochKey(adminId));
    }

    private void EvictLocalAllEntries()
    {
        lock (_evictionLock)
        {
            _globalEvictionSource.Cancel();
            _globalEvictionSource.Dispose();
            _globalEvictionSource = new CancellationTokenSource();
        }
    }

    private void PublishDistributedAdminEpoch(Guid adminId)
    {
        if (_distributedCache is null)
            return;

        try
        {
            var epoch = Guid.NewGuid().ToString("N");
            _distributedCache.SetString(
                DistributedAdminEpochKey(adminId),
                epoch,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(35),
                }
            );
            _cache.Set(LocalAdminEpochKey(adminId), epoch, CreateCacheOptions());
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Distributed admin epoch publish skipped for {AdminId}", adminId);
        }
    }

    private void PublishDistributedGlobalEpoch()
    {
        if (_distributedCache is null)
            return;

        try
        {
            var epoch = Guid.NewGuid().ToString("N");
            _distributedCache.SetString(
                DistributedGlobalEpochKey,
                epoch,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(35),
                }
            );
            _localGlobalEpoch = epoch;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Distributed global epoch publish skipped");
        }
    }

    private async Task EnsureDistributedEpochFreshAsync(Guid adminId, CancellationToken ct)
    {
        if (_distributedCache is null)
            return;

        var nowTicks = Environment.TickCount64;
        var lastCheck = _lastEpochCheckTicks.GetOrAdd(adminId, 0);
        if (nowTicks - lastCheck < 1000)
        {
            return;
        }

        _lastEpochCheckTicks[adminId] = nowTicks;

        try
        {
            var remoteGlobalEpoch = await _distributedCache.GetStringAsync(
                DistributedGlobalEpochKey,
                ct
            );
            if (
                !string.IsNullOrEmpty(remoteGlobalEpoch)
                && !string.Equals(remoteGlobalEpoch, _localGlobalEpoch, StringComparison.Ordinal)
            )
            {
                EvictLocalAllEntries();
                _localGlobalEpoch = remoteGlobalEpoch;
            }

            var remoteAdminEpoch = await _distributedCache.GetStringAsync(
                DistributedAdminEpochKey(adminId),
                ct
            );
            if (!string.IsNullOrEmpty(remoteAdminEpoch))
            {
                var localAdminEpoch = _cache.Get<string>(LocalAdminEpochKey(adminId));
                if (!string.Equals(remoteAdminEpoch, localAdminEpoch, StringComparison.Ordinal))
                {
                    EvictLocalAdminEntries(adminId);
                    _cache.Set(LocalAdminEpochKey(adminId), remoteAdminEpoch, CreateCacheOptions());
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Distributed epoch check skipped for admin {AdminId}", adminId);
        }
    }
}
