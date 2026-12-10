using Core.Application.Abstractions;

namespace Hrms.Application.Services;

/// <summary>
/// Centralized branch operational scope enforcement helper for HRMS query and command handlers.
/// Delegates authorization decisions fail-closed to <see cref="IOperationalScopeAccessResolver"/>
/// using the canonical <c>branches.scope-override</c> tenant-wide override permission.
/// </summary>
public static partial class HrmsBranchScopeHelper
{
    public const string BranchOverridePermission = "branches.scope-override";

    public static bool IsTenantWideBypass(ICurrentUser? currentUser) =>
        currentUser is not null
        && currentUser.IsSystemProtectedAdmin
        && !currentUser.IsPersonalAccessToken;

    /// <summary>
    /// Resolves whether the current actor holds explicit tenant-wide branch scope via
    /// <see cref="IOperationalScopeAccessResolver.HasTenantWideScopeAsync"/>, failing closed when
    /// required dependencies or tenant context are absent.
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

        if (IsTenantWideBypass(currentUser))
        {
            return true;
        }

        var tenantId = ResolveEffectiveTenantId(currentUser, explicitTenantId);
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return false;
        }

        if (
            currentUser.TenantId.HasValue
            && currentUser.TenantId.Value != Guid.Empty
            && currentUser.TenantId.Value != tenantId.Value
            && !currentUser.CanAccessTenant(tenantId.Value)
        )
        {
            return false;
        }

        return await scopeResolver.HasTenantWideScopeAsync(
            tenantId.Value,
            BranchOverridePermission,
            ct
        );
    }

    public static async Task<bool> CanAccessExplicitBranchAsync(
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

        if (IsTenantWideBypass(currentUser))
        {
            return true;
        }

        var tenantId = ResolveEffectiveTenantId(currentUser, explicitTenantId);
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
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
    /// Enforces operational branch access for a staff-owned record. When <paramref name="staffHomeBranchId"/>
    /// is populated, checks <see cref="CanAccessExplicitBranchAsync"/>; when unassigned (<see langword="null"/>
    /// or empty), requires explicit tenant-wide scope via <see cref="HasTenantWideScopeAsync"/>.
    /// </summary>
    public static async Task<bool> CanAccessStaffBranchAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        Guid? staffHomeBranchId,
        CancellationToken ct,
        Guid? explicitTenantId = null
    )
    {
        if (scopeResolver is null || currentUser is null)
        {
            return false;
        }

        if (staffHomeBranchId is { } branchId && branchId != Guid.Empty)
        {
            return await CanAccessExplicitBranchAsync(
                scopeResolver,
                currentUser,
                branchId,
                ct,
                explicitTenantId
            );
        }

        return await HasTenantWideScopeAsync(scopeResolver, currentUser, ct, explicitTenantId);
    }

    /// <summary>
    /// Returns <see langword="null"/> when the caller is unrestricted
    /// (<see cref="HasTenantWideScopeAsync"/>); otherwise resolves the subset of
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

        if (await HasTenantWideScopeAsync(scopeResolver, currentUser, ct))
        {
            return null;
        }

        var tenantId = ResolveEffectiveTenantId(currentUser, null);
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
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

        var tenantId = ResolveEffectiveTenantId(currentUser, null);
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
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

    public static Guid? ResolveEffectiveTenantId(ICurrentUser currentUser, Guid? explicitTenantId)
    {
        if (explicitTenantId is { } explicitTid && explicitTid != Guid.Empty)
        {
            return explicitTid;
        }

        if (currentUser.EffectiveTenantId is { } effectiveTid && effectiveTid != Guid.Empty)
        {
            return effectiveTid;
        }

        return currentUser.TenantId is { } tid && tid != Guid.Empty ? tid : null;
    }
}
