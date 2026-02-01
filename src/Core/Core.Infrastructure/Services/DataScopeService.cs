using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of data scope service.
/// Resolves effective scope from Permission + RolePermission override.
/// </summary>
public class DataScopeService : IDataScopeService
{
    private readonly ICurrentUser _currentUser;
    private readonly ITenantHierarchyService? _tenantHierarchyService;

    public DataScopeService(
        ICurrentUser currentUser,
        ITenantHierarchyService? tenantHierarchyService = null)
    {
        _currentUser = currentUser;
        _tenantHierarchyService = tenantHierarchyService;
    }

    public Task<string> GetEffectiveScopeAsync(string permissionCode, CancellationToken ct = default)
    {
        // If system admin is operating in a tenant context, scope to that tenant
        if (_currentUser.ContextTenantId.HasValue)
        {
            return Task.FromResult(DataScope.ContextTenant);
        }

        // Super admin always has all_tenants scope
        if (_currentUser.HasRole("SUPER_ADMIN"))
        {
            return Task.FromResult(DataScope.AllTenants);
        }

        // Check if user has hierarchy access via their claims
        if (_currentUser.IncludeChildTenants && !string.IsNullOrEmpty(_currentUser.TenantHierarchyPath))
        {
            return Task.FromResult(DataScope.Hierarchy);
        }

        // Default: own tenant scope
        if (_currentUser.TenantId.HasValue)
        {
            return Task.FromResult(DataScope.OwnTenant);
        }

        // No tenant = global access (but typically restricted by permissions)
        return Task.FromResult(DataScope.AllTenants);
    }

    public bool CanAccessScope(string requiredScope)
    {
        // Super admin can access any scope
        if (_currentUser.HasRole("SUPER_ADMIN"))
            return true;

        var userScope = GetCurrentUserScope();

        return requiredScope switch
        {
            DataScope.Own => true, // Everyone can access own data
            DataScope.OwnTenant => userScope is DataScope.OwnTenant or DataScope.Hierarchy or DataScope.AllTenants,
            DataScope.Hierarchy => userScope is DataScope.Hierarchy or DataScope.AllTenants,
            DataScope.AllTenants => userScope == DataScope.AllTenants,
            _ => false
        };
    }

    public async Task<IReadOnlyList<Guid>?> GetAccessibleTenantIdsAsync(string permissionCode, CancellationToken ct = default)
    {
        var scope = await GetEffectiveScopeAsync(permissionCode, ct);

        return scope switch
        {
            DataScope.AllTenants => null, // null means no restriction
            DataScope.ContextTenant when _currentUser.ContextTenantId.HasValue => new[] { _currentUser.ContextTenantId.Value },
            DataScope.Hierarchy => await GetHierarchyTenantIdsAsync(ct),
            DataScope.OwnTenant when _currentUser.TenantId.HasValue => new[] { _currentUser.TenantId.Value },
            _ => Array.Empty<Guid>()
        };
    }

    private string GetCurrentUserScope()
    {
        if (_currentUser.HasRole("SUPER_ADMIN"))
            return DataScope.AllTenants;

        if (_currentUser.IncludeChildTenants && !string.IsNullOrEmpty(_currentUser.TenantHierarchyPath))
            return DataScope.Hierarchy;

        if (_currentUser.TenantId.HasValue)
            return DataScope.OwnTenant;

        return DataScope.AllTenants;
    }

    private async Task<IReadOnlyList<Guid>> GetHierarchyTenantIdsAsync(CancellationToken ct)
    {
        if (_tenantHierarchyService == null || !_currentUser.TenantId.HasValue)
            return _currentUser.TenantId.HasValue ? new[] { _currentUser.TenantId.Value } : Array.Empty<Guid>();

        var descendantIds = await _tenantHierarchyService.GetDescendantIdsAsync(_currentUser.TenantId.Value, ct);
        var result = new List<Guid> { _currentUser.TenantId.Value };
        result.AddRange(descendantIds);
        return result;
    }
}
