namespace CRM.Infrastructure.Services;

/// <summary>
/// Request-scoped memoization caches for cross-module organization and hierarchy readers
/// in <see cref="CrmRecordVisibilityPolicy"/>.
/// </summary>
public sealed partial class CrmRecordVisibilityPolicy
{
    private readonly Dictionary<(Guid, Guid), IReadOnlySet<Guid>> _memberTeamIdsCache = new();
    private readonly Dictionary<(Guid, Guid), IReadOnlySet<Guid>> _ledTeamIdsCache = new();
    private readonly Dictionary<(Guid, Guid, int), IReadOnlySet<Guid>> _subordinateUserIdsCache =
        new();
    private readonly Dictionary<(Guid, Guid), IReadOnlySet<Guid>> _branchColleagueUserIdsCache =
        new();
    private readonly Dictionary<(Guid, Guid), IReadOnlySet<Guid>> _departmentColleagueUserIdsCache =
        new();
    private readonly Dictionary<string, IReadOnlySet<Guid>?> _accessibleHierarchyTenantsCache = new(
        StringComparer.OrdinalIgnoreCase
    );

    private static async Task<IReadOnlySet<Guid>> GetOrFetchGuidSetAsync<TKey>(
        Dictionary<TKey, IReadOnlySet<Guid>> cache,
        TKey key,
        Func<Task<IReadOnlySet<Guid>>> loader
    )
        where TKey : notnull
    {
        if (cache.TryGetValue(key, out var cached))
            return cached;

        var resolved = await loader();
        cache[key] = resolved;
        return resolved;
    }

    private Task<IReadOnlySet<Guid>> GetCachedMemberTeamIdsAsync(
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    ) =>
        _teamMembershipReader is null
            ? Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>())
            : GetOrFetchGuidSetAsync(_memberTeamIdsCache, (tenantId, callerUserId), () =>
                _teamMembershipReader.GetMemberTeamIdsAsync(tenantId, callerUserId, ct)
            );

    private Task<IReadOnlySet<Guid>> GetCachedLedTeamIdsAsync(
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    ) =>
        _teamMembershipReader is null
            ? Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>())
            : GetOrFetchGuidSetAsync(_ledTeamIdsCache, (tenantId, callerUserId), () =>
                _teamMembershipReader.GetLedTeamIdsAsync(tenantId, callerUserId, ct)
            );

    private Task<IReadOnlySet<Guid>> GetCachedSubordinateUserIdsAsync(
        Guid tenantId,
        Guid callerUserId,
        int maxDepth,
        CancellationToken ct
    ) =>
        _staffReader is null
            ? Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>())
            : GetOrFetchGuidSetAsync(
                _subordinateUserIdsCache,
                (tenantId, callerUserId, maxDepth),
                () =>
                    _staffReader.GetSubordinateUserIdsAsync(
                        tenantId,
                        callerUserId,
                        maxDepth: maxDepth,
                        ct: ct
                    )
            );

    private Task<IReadOnlySet<Guid>> GetCachedBranchColleagueUserIdsAsync(
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    ) =>
        _staffReader is null
            ? Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>())
            : GetOrFetchGuidSetAsync(_branchColleagueUserIdsCache, (tenantId, callerUserId), () =>
                _staffReader.GetColleagueUserIdsInSameBranchesAsync(tenantId, callerUserId, ct)
            );

    private Task<IReadOnlySet<Guid>> GetCachedDepartmentColleagueUserIdsAsync(
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    ) =>
        _staffReader is null
            ? Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>())
            : GetOrFetchGuidSetAsync(
                _departmentColleagueUserIdsCache,
                (tenantId, callerUserId),
                () =>
                    _staffReader.GetColleagueUserIdsInSameDepartmentsAsync(
                        tenantId,
                        callerUserId,
                        ct
                    )
            );

    private async Task<IReadOnlySet<Guid>?> GetCachedAccessibleHierarchyTenantIdsAsync(
        string actionCode,
        CancellationToken ct
    )
    {
        if (_dataScopeService is null)
            return null;

        if (_accessibleHierarchyTenantsCache.TryGetValue(actionCode, out var cached))
            return cached;

        var accessible = await _dataScopeService.GetAccessibleTenantIdsAsync(actionCode, ct);
        var set = accessible is { Count: > 0 } ? accessible.ToHashSet() : null;
        _accessibleHierarchyTenantsCache[actionCode] = set;
        return set;
    }
}
