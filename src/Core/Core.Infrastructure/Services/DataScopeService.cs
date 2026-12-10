using Core.Application.Abstractions;
using Core.Application.Common;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of data scope service.
/// Resolves effective scope from Permission + RolePermission override.
/// </summary>
public class DataScopeService : IDataScopeService
{
    private readonly ICurrentUser _currentUser;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly IScopeGrantResolver? _scopeGrantResolver;

    public DataScopeService(
        ICurrentUser currentUser,
        ITenantHierarchyService? tenantHierarchyService = null,
        IScopeGrantResolver? scopeGrantResolver = null
    )
    {
        _currentUser = currentUser;
        _tenantHierarchyService = tenantHierarchyService;
        _scopeGrantResolver = scopeGrantResolver;
    }

    public async Task<string> GetEffectiveScopeAsync(
        string permissionCode,
        CancellationToken ct = default
    )
    {
        var (scope, _, _) = await ResolveEffectiveScopeInternalAsync(permissionCode, ct);
        return scope;
    }

    private async Task<(
        string Scope,
        bool FromActiveScopeGrant,
        bool IsDeniedInContext
    )> ResolveEffectiveScopeInternalAsync(string permissionCode, CancellationToken ct)
    {
        // Priority 1: Drill-down context ALWAYS wins.
        // When an admin drills down into a tenant, they see that tenant's data + children,
        // regardless of their own scope overrides or super admin status.
        if (_currentUser.ContextTenantId.HasValue)
        {
            var hasContextPerm = _currentUser.HasPermissionForTenant(
                permissionCode,
                _currentUser.ContextTenantId.Value
            );
            return hasContextPerm
                ? (DataScope.ContextTenant, false, false)
                : (DataScope.Own, false, true);
        }

        // Priority 2 (Wave 2A-02): ad-hoc ScopeGrant override, if one is active for this admin
        // and permission. Takes priority over the role-level cached override below because a
        // grant is a deliberate, auditable, time-bound exception issued for this specific admin.
        // Never allow a ScopeGrant to synthesize a permission the caller does not hold, nor honor
        // expired grants.
        if (
            _scopeGrantResolver is not null
            && _currentUser.Id.HasValue
            && (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(permissionCode))
        )
        {
            var grantedScope = await _scopeGrantResolver.GetActiveGrantAsync(
                _currentUser.Id.Value,
                permissionCode,
                ct
            );
            if (
                grantedScope is not null
                && (
                    !grantedScope.ExpiresAt.HasValue
                    || grantedScope.ExpiresAt.Value > DateTime.UtcNow
                )
            )
            {
                return (NormalizeScope(grantedScope.Scope), true, false);
            }
        }

        // Priority 3: Check for permission-specific scope override from server-side cache
        if (_currentUser.PermissionScopes.TryGetValue(permissionCode, out var scopeOverride))
        {
            // Normalize scope alias for backward compatibility
            return (NormalizeScope(scopeOverride), false, false);
        }

        // Priority 4: System protected admin always has all_tenants scope
        if (_currentUser.IsSystemProtectedAdmin)
        {
            return (DataScope.AllTenants, false, false);
        }

        // Priority 5: Check if user has hierarchy access via their claims
        if (
            _currentUser.IncludeChildTenants
            && !string.IsNullOrEmpty(_currentUser.TenantHierarchyPath)
        )
        {
            return (DataScope.Hierarchy, false, false);
        }

        // Default: own tenant scope
        if (_currentUser.TenantId.HasValue)
        {
            return (DataScope.OwnTenant, false, false);
        }

        // A tenantless principal is not automatically a platform-wide principal.
        // Only the system-protected admin or an explicit active ScopeGrant receives unrestricted tenant scope.
        // ResolveAllTenantsAsync returns an empty set for other tenantless callers.
        return (DataScope.OwnTenant, false, false);
    }

    public bool CanAccessScope(string requiredScope)
    {
        // System protected admin can access any scope
        if (_currentUser.IsSystemProtectedAdmin)
            return true;

        var userScope = GetCurrentUserScope();

        return requiredScope switch
        {
            DataScope.Own => true, // Everyone can access own data
            DataScope.OwnTenant => userScope
                is DataScope.OwnTenant
                    or DataScope.Hierarchy
                    or DataScope.AllTenants,
            DataScope.Hierarchy => userScope is DataScope.Hierarchy or DataScope.AllTenants,
            DataScope.AllTenants => userScope == DataScope.AllTenants,
            _ => false,
        };
    }

    public async Task<IReadOnlyList<Guid>?> GetAccessibleTenantIdsAsync(
        string permissionCode,
        CancellationToken ct = default
    )
    {
        var (scope, fromActiveScopeGrant, isDeniedInContext) =
            await ResolveEffectiveScopeInternalAsync(permissionCode, ct);

        if (isDeniedInContext)
        {
            return Array.Empty<Guid>();
        }

        return scope switch
        {
            DataScope.AllTenants => await ResolveAllTenantsAsync(fromActiveScopeGrant, ct),
            DataScope.ContextTenant when _currentUser.ContextTenantId.HasValue =>
                await GetContextTenantWithChildrenAsync(ct),
            DataScope.Hierarchy => await GetHierarchyTenantIdsAsync(ct),
            // Option D Axis 1 vs Axis 2 separation: legacy ScopeOverride="own" restricts intra-tenant
            // record visibility (Axis 2), NEVER inter-tenant reachability for a valid tenant principal.
            DataScope.OwnTenant or DataScope.Own when _currentUser.TenantId.HasValue => new[]
            {
                _currentUser.TenantId.Value,
            },
            _ => Array.Empty<Guid>(),
        };
    }

    private string GetCurrentUserScope()
    {
        if (_currentUser.IsSystemProtectedAdmin)
            return DataScope.AllTenants;

        if (
            _currentUser.IncludeChildTenants
            && !string.IsNullOrEmpty(_currentUser.TenantHierarchyPath)
        )
            return DataScope.Hierarchy;

        if (_currentUser.TenantId.HasValue)
            return DataScope.OwnTenant;

        // Tenantless non-protected principals have no tenant scope. Do not let a
        // broad permission scope turn this into cross-tenant access.
        return DataScope.Own;
    }

    private async Task<IReadOnlyList<Guid>> GetHierarchyTenantIdsAsync(CancellationToken ct)
    {
        if (_tenantHierarchyService == null || !_currentUser.TenantId.HasValue)
            return _currentUser.TenantId.HasValue
                ? new[] { _currentUser.TenantId.Value }
                : Array.Empty<Guid>();

        var descendantIds = await _tenantHierarchyService.GetDescendantIdsAsync(
            _currentUser.TenantId.Value,
            ct
        );
        var result = new List<Guid> { _currentUser.TenantId.Value };
        result.AddRange(descendantIds);
        return result;
    }

    /// <summary>
    /// Resolves ContextTenant scope: the drilled-into tenant + all its descendants,
    /// or strictly the explicit member tenant when operating in standing MembershipMode.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> GetContextTenantWithChildrenAsync(CancellationToken ct)
    {
        var contextId = _currentUser.ContextTenantId!.Value;

        if (_currentUser.IsMembershipContext || _tenantHierarchyService == null)
            return new[] { contextId };

        var descendants = await _tenantHierarchyService.GetDescendantIdsAsync(contextId, ct);
        var result = new List<Guid> { contextId };
        result.AddRange(descendants);
        return result;
    }

    /// <summary>
    /// Resolves AllTenants scope with safety cap:
    /// - System admins (no home tenant) → null (unrestricted)
    /// - Tenant admins → capped to their own hierarchy (can NEVER see upward)
    /// </summary>
    private async Task<IReadOnlyList<Guid>?> ResolveAllTenantsAsync(
        bool fromActiveScopeGrant,
        CancellationToken ct
    )
    {
        // Only the protected system admin or an explicit persisted active ScopeGrant is unrestricted.
        // A missing home tenant on any other principal (even with RolePermission.ScopeOverride) must fail closed.
        if (!_currentUser.ClaimTenantId.HasValue)
        {
            return _currentUser.IsSystemProtectedAdmin || fromActiveScopeGrant
                ? null
                : Array.Empty<Guid>();
        }

        // Tenant admin with "all_tenants" → cap to own hierarchy
        // This prevents a tenant admin from EVER seeing parent/sibling tenant data
        if (_tenantHierarchyService == null)
            return new[] { _currentUser.ClaimTenantId.Value };

        var descendants = await _tenantHierarchyService.GetDescendantIdsAsync(
            _currentUser.ClaimTenantId.Value,
            ct
        );
        var result = new List<Guid> { _currentUser.ClaimTenantId.Value };
        result.AddRange(descendants);
        return result;
    }

    /// <summary>
    /// Normalizes scope aliases for backward compatibility.
    /// Maps "all" to "all_tenants" as they were used interchangeably in some seeding code.
    /// </summary>
    private static string NormalizeScope(string scope)
    {
        // ALWAYS normalize to lowercase and match against known scopes
        return scope.Trim().ToLowerInvariant() switch
        {
            "all" => DataScope.AllTenants,
            "global" => DataScope.AllTenants,
            "all_tenants" => DataScope.AllTenants, // Explicit match!
            "own_tenant" => DataScope.OwnTenant,
            "own" => DataScope.Own,
            "hierarchy" => DataScope.Hierarchy,
            "context_tenant" => DataScope.ContextTenant,
            _ => DataScope.Own, // Fail closed on unrecognized scope strings instead of widening to own_tenant
        };
    }
}
