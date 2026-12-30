using Core.Application.Abstractions;

namespace Core.Application.Authorization;

/// <summary>
/// Implementation of permission checker using current user context.
/// Supports hierarchical tenant access checking.
/// </summary>
public class PermissionChecker : IPermissionChecker
{
    private readonly ICurrentUser _currentUser;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly HashSet<string> _permissions;
    private readonly Guid? _tenantId;
    private readonly bool _isSystemProtectedUser;
    private readonly bool _bypassPermissionChecks;

    public PermissionChecker(
        ICurrentUser currentUser,
        ITenantHierarchyService? tenantHierarchyService = null
    )
    {
        _currentUser = currentUser;
        _tenantHierarchyService = tenantHierarchyService;
        _permissions = currentUser.Permissions is not null
            ? new HashSet<string>(currentUser.Permissions, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _tenantId = currentUser.TenantId;
        _isSystemProtectedUser = currentUser.IsSystemProtectedUser;
        _bypassPermissionChecks =
            currentUser.IsSystemProtectedUser
            && !currentUser.IsPersonalAccessToken
            && !currentUser.IsMembershipContext;
    }

    public bool HasPermission(string permission) =>
        _bypassPermissionChecks || _permissions.Contains(permission);

    public bool HasAnyPermission(params string[] permissions) =>
        _bypassPermissionChecks || permissions.Any(p => _permissions.Contains(p));

    public bool HasAllPermissions(params string[] permissions) =>
        _bypassPermissionChecks || permissions.All(p => _permissions.Contains(p));

    public Guid? GetCurrentTenantId() => _tenantId;

    public bool CanAccessTenant(Guid tenantId)
    {
        // System protected user can access any tenant
        if (_isSystemProtectedUser)
            return true;

        // Platform-level users (no tenant) who are System Protected User can access any tenant.
        // Regular platform users should only access via explicit ContextTenantId (drill-down).
        if (!_tenantId.HasValue)
            return false;

        // Direct match
        if (_tenantId == tenantId)
            return true;

        // Hierarchy check not possible synchronously without service
        // Use CanAccessTenantAsync for full hierarchy checking
        return false;
    }

    /// <summary>
    /// Async version of CanAccessTenant that properly checks hierarchy.
    /// Use this in command/query handlers.
    /// </summary>
    public async Task<bool> CanAccessTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        // System protected user can access any tenant
        if (_isSystemProtectedUser)
            return true;

        // Platform-level users (no tenant) who are System Protected User can access any tenant.
        // Regular platform users should only access via explicit ContextTenantId (drill-down).
        if (!_tenantId.HasValue)
            return false;

        // Direct match
        if (_tenantId == tenantId)
            return true;

        // Check if target tenant is a descendant of user's assigned tenant
        if (_tenantHierarchyService != null)
        {
            return await _tenantHierarchyService.IsDescendantOrSameAsync(
                _tenantId.Value,
                tenantId,
                ct
            );
        }

        return false;
    }
}
