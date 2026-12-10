using Core.Application.Authorization;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Bound Grant and RecordScope cache read accessors for <see cref="AdminPermissionCache"/>.
/// </summary>
public partial class AdminPermissionCache
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> GetPermissionRecordScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(adminId, ct);

        if (
            _cache.TryGetValue(
                PermissionRecordScopesKey(adminId),
                out IReadOnlyDictionary<string, string>? cached
            )
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(
                PermissionRecordScopesKey(adminId),
                out IReadOnlyDictionary<string, string>? loaded
            )
            && loaded != null
            ? loaded
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BoundGrant>> GetBoundGrantsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(adminId, ct);

        if (
            _cache.TryGetValue(BoundGrantsKey(adminId), out IReadOnlyList<BoundGrant>? cached)
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(BoundGrantsKey(adminId), out IReadOnlyList<BoundGrant>? loaded)
            && loaded != null
            ? loaded
            : Array.Empty<BoundGrant>();
    }
}
