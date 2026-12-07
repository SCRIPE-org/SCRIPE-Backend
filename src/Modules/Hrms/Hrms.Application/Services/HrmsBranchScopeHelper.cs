using Core.Application.Abstractions;

namespace Hrms.Application.Services;

/// <summary>
/// Centralized branch operational scope enforcement helper for HRMS query and command handlers.
/// Delegates authorization decisions fail-closed to <see cref="IOperationalScopeAccessResolver"/>
/// using the canonical <c>branches.scope-override</c> tenant-wide override permission.
/// </summary>
public static class HrmsBranchScopeHelper
{
    public const string BranchOverridePermission = "branches.scope-override";

    public static bool IsTenantWideBypass(ICurrentUser? currentUser) =>
        currentUser is not null && currentUser.IsSystemProtectedAdmin;

    public static async Task<bool> CanAccessExplicitBranchAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        Guid branchId,
        CancellationToken ct
    )
    {
        if (scopeResolver is null || currentUser is null)
        {
            return false;
        }

        if (IsTenantWideBypass(currentUser))
        {
            return true;
        }

        if (currentUser.TenantId is not { } tenantId || tenantId == Guid.Empty)
        {
            return false;
        }

        return await scopeResolver.CanAccessBranchAsync(
            tenantId,
            branchId,
            BranchOverridePermission,
            ct
        );
    }

    /// <summary>
    /// Returns <see langword="null"/> when the caller is unrestricted
    /// (<see cref="ICurrentUser.IsSystemProtectedAdmin"/> or explicit <c>branches.scope-override</c> holder
    /// with an active <see cref="IOperationalScopeAccessResolver"/>); otherwise resolves the subset of
    /// <paramref name="candidateBranchIds"/> the caller may access, failing closed when dependencies are missing.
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

        if (IsTenantWideBypass(currentUser) || currentUser.HasPermission(BranchOverridePermission))
        {
            return null;
        }

        if (currentUser.TenantId is not { } tenantId || tenantId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var distinct = candidateBranchIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var allowed = await scopeResolver.GetAccessibleBranchIdsAsync(
            tenantId,
            distinct,
            BranchOverridePermission,
            ct
        );

        return allowed.ToHashSet();
    }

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

        if (IsTenantWideBypass(currentUser) || currentUser.HasPermission(BranchOverridePermission))
        {
            return (false, null, false);
        }

        if (currentUser.TenantId is not { } tenantId || tenantId == Guid.Empty)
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
            return (false, null, false);
        }

        var allowed = await scopeResolver.GetAccessibleBranchIdsAsync(
            tenantId,
            nonEmpty,
            BranchOverridePermission,
            ct
        );

        if (allowed.Count == 0)
        {
            return (true, Array.Empty<Guid>(), false);
        }

        return allowed.Count < nonEmpty.Count ? (false, allowed, false) : (false, null, false);
    }
}
