using Core.Application.Abstractions;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Centralized branch operational scope and tenant-context authorization helper for
/// OrganizationCore command handlers, query handlers, lookup providers, and existence checks.
/// </summary>
public static class OrganizationBranchScopeHelper
{
    public const string BranchOverridePermission = "branches.scope-override";

    public static bool IsInteractiveSystemAdmin(ICurrentUser? currentUser) =>
        currentUser is not null
        && currentUser.IsSystemProtectedAdmin
        && !currentUser.IsPersonalAccessToken;

    public static Guid? ResolveEffectiveTenantId(
        ICurrentUser? currentUser,
        Guid? explicitTenantId = null
    )
    {
        if (explicitTenantId is { } explicitTid && explicitTid != Guid.Empty)
        {
            return explicitTid;
        }

        if (currentUser is null)
        {
            return null;
        }

        if (currentUser.EffectiveTenantId is { } effectiveTid && effectiveTid != Guid.Empty)
        {
            return effectiveTid;
        }

        return currentUser.TenantId is { } tid && tid != Guid.Empty ? tid : null;
    }

    public static bool IsCallerAuthorizedForTenant(ICurrentUser? currentUser, Guid tenantId)
    {
        if (currentUser is null || tenantId == Guid.Empty)
        {
            return false;
        }

        if (IsInteractiveSystemAdmin(currentUser))
        {
            return true;
        }

        if (currentUser.TenantId == tenantId || currentUser.EffectiveTenantId == tenantId)
        {
            return true;
        }

        return currentUser.CanAccessTenant(tenantId);
    }

    /// <summary>
    /// Returns true only when the caller holds tenant-wide operational branch scope
    /// (<see cref="IOperationalScopeAccessResolver.HasTenantWideScopeAsync"/> or an interactive
    /// non-PAT system-protected admin). Fails closed when required context/dependencies are absent.
    /// </summary>
    public static async Task<bool> HasTenantWideScopeAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        CancellationToken ct,
        Guid? explicitTenantId = null
    )
    {
        if (scopeResolver is null || currentUser is null)
        {
            return false;
        }

        if (IsInteractiveSystemAdmin(currentUser))
        {
            return true;
        }

        var tenantId = ResolveEffectiveTenantId(currentUser, explicitTenantId);
        if (!tenantId.HasValue || !IsCallerAuthorizedForTenant(currentUser, tenantId.Value))
        {
            return false;
        }

        return await scopeResolver.HasTenantWideScopeAsync(
            tenantId.Value,
            BranchOverridePermission,
            ct
        );
    }

    /// <summary>
    /// Verifies operational access to a specific branch within the effective or explicit tenant,
    /// failing closed when dependencies, tenant access, or branch scope are absent.
    /// </summary>
    public static async Task<bool> CanAccessBranchAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        Guid branchId,
        CancellationToken ct,
        Guid? explicitTenantId = null
    )
    {
        if (scopeResolver is null || currentUser is null || branchId == Guid.Empty)
        {
            return false;
        }

        if (IsInteractiveSystemAdmin(currentUser))
        {
            return true;
        }

        var tenantId = ResolveEffectiveTenantId(currentUser, explicitTenantId);
        if (!tenantId.HasValue || !IsCallerAuthorizedForTenant(currentUser, tenantId.Value))
        {
            return false;
        }

        return await scopeResolver.CanAccessBranchAsync(
            tenantId.Value,
            branchId,
            BranchOverridePermission,
            ct
        );
    }

    /// <summary>
    /// Resolves list-level operational branch filtering. Returns <c>ShortCircuitEmpty = true</c>
    /// when the caller has zero accessible branches, <c>AllowedBranchIds = null</c> when the caller
    /// is unrestricted (<see cref="HasTenantWideScopeAsync"/>), or the non-empty authorized branch ID set.
    /// </summary>
    public static async Task<(
        bool ShortCircuitEmpty,
        IReadOnlyCollection<Guid>? AllowedBranchIds,
        bool PostFilterFallback
    )> ResolveListBranchFilterAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        Func<CancellationToken, Task<IReadOnlyList<Guid>?>> getDistinctTenantBranches,
        CancellationToken ct
    )
    {
        if (scopeResolver is null || currentUser is null)
        {
            return (true, Array.Empty<Guid>(), false);
        }

        if (await HasTenantWideScopeAsync(scopeResolver, currentUser, ct))
        {
            return (false, null, false);
        }

        var tenantId = ResolveEffectiveTenantId(currentUser);
        if (!tenantId.HasValue || !IsCallerAuthorizedForTenant(currentUser, tenantId.Value))
        {
            return (true, Array.Empty<Guid>(), false);
        }

        var distinct = await getDistinctTenantBranches(ct);
        if (distinct is null)
        {
            return (false, null, true);
        }

        var nonEmpty = distinct.Where(id => id != Guid.Empty).Distinct().ToList();
        if (nonEmpty.Count == 0)
        {
            return (true, Array.Empty<Guid>(), false);
        }

        var allowed = await scopeResolver.GetAccessibleBranchIdsAsync(
            tenantId.Value,
            nonEmpty,
            BranchOverridePermission,
            ct
        );

        if (allowed.Count == 0)
        {
            return (true, Array.Empty<Guid>(), false);
        }

        return (false, allowed, false);
    }

    /// <summary>
    /// Filters an already-loaded candidate set of branch IDs for post-filter fallback paths.
    /// </summary>
    public static async Task<HashSet<Guid>?> ResolveAccessibleBranchesAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        IEnumerable<Guid> candidateBranchIds,
        CancellationToken ct
    )
    {
        if (scopeResolver is null || currentUser is null)
        {
            return new HashSet<Guid>();
        }

        if (await HasTenantWideScopeAsync(scopeResolver, currentUser, ct))
        {
            return null;
        }

        var tenantId = ResolveEffectiveTenantId(currentUser);
        if (!tenantId.HasValue || !IsCallerAuthorizedForTenant(currentUser, tenantId.Value))
        {
            return new HashSet<Guid>();
        }

        var distinct = candidateBranchIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var allowed = await scopeResolver.GetAccessibleBranchIdsAsync(
            tenantId.Value,
            distinct,
            BranchOverridePermission,
            ct
        );
        return allowed.ToHashSet();
    }
}
