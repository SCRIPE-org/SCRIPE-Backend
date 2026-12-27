using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Identity.Infrastructure.Services;

public sealed partial class UserPermissionCache
{
    private static readonly ConcurrentDictionary<Guid, DateTime> PendingDelegationBoundaries =
        new();

    internal static void RecordDelegationBoundary(Guid userId, DateTime? boundaryUtc)
    {
        if (boundaryUtc is DateTime b && b > DateTime.UtcNow)
        {
            PendingDelegationBoundaries.AddOrUpdate(userId, b, (_, existing) =>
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

    private void EvictLocalUserEntries(Guid userId)
    {
        _cache.Remove(PermissionsKey(userId));
        _cache.Remove(RolesKey(userId));
        _cache.Remove(RestrictedFieldsKey(userId));
        _cache.Remove(PermissionScopesKey(userId));
        _cache.Remove(PermissionRecordScopesKey(userId));
        _cache.Remove(BoundGrantsKey(userId));
        _cache.Remove(IsSystemProtectedKey(userId));
        _cache.Remove(LocalUserEpochKey(userId));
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

    private void PublishDistributedUserEpoch(Guid userId)
    {
        if (_distributedCache is null)
            return;

        try
        {
            var epoch = Guid.NewGuid().ToString("N");
            _distributedCache.SetString(
                DistributedUserEpochKey(userId),
                epoch,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(35),
                }
            );
            _cache.Set(LocalUserEpochKey(userId), epoch, CreateCacheOptions());
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Distributed user epoch publish skipped for {UserId}", userId);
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

    private async Task EnsureDistributedEpochFreshAsync(Guid userId, CancellationToken ct)
    {
        if (_distributedCache is null)
            return;

        var nowTicks = Environment.TickCount64;
        var lastCheck = _lastEpochCheckTicks.GetOrAdd(userId, 0);
        if (nowTicks - lastCheck < 1000)
        {
            return;
        }

        _lastEpochCheckTicks[userId] = nowTicks;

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

            var remoteUserEpoch = await _distributedCache.GetStringAsync(
                DistributedUserEpochKey(userId),
                ct
            );
            if (!string.IsNullOrEmpty(remoteUserEpoch))
            {
                var localUserEpoch = _cache.Get<string>(LocalUserEpochKey(userId));
                if (!string.Equals(remoteUserEpoch, localUserEpoch, StringComparison.Ordinal))
                {
                    EvictLocalUserEntries(userId);
                    _cache.Set(LocalUserEpochKey(userId), remoteUserEpoch, CreateCacheOptions());
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Distributed epoch check skipped for user {UserId}", userId);
        }
    }
}
