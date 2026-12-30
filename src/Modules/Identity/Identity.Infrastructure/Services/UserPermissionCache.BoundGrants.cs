using Core.Application.Authorization;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Bound Grant and RecordScope cache read accessors for <see cref="UserPermissionCache"/>.
/// </summary>
public partial class UserPermissionCache
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> GetPermissionRecordScopesAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        if (
            _cache.TryGetValue(
                PermissionRecordScopesKey(userId),
                out IReadOnlyDictionary<string, string>? cached
            )
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(userId, ct);

        return
            _cache.TryGetValue(
                PermissionRecordScopesKey(userId),
                out IReadOnlyDictionary<string, string>? loaded
            )
            && loaded != null
            ? loaded
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BoundGrant>> GetBoundGrantsAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        if (
            _cache.TryGetValue(BoundGrantsKey(userId), out IReadOnlyList<BoundGrant>? cached)
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(userId, ct);

        return
            _cache.TryGetValue(BoundGrantsKey(userId), out IReadOnlyList<BoundGrant>? loaded)
            && loaded != null
            ? loaded
            : Array.Empty<BoundGrant>();
    }
}
