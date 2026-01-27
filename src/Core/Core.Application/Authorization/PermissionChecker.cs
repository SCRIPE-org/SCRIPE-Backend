using Core.Application.Abstractions;

namespace Core.Application.Authorization;

/// <summary>
/// Implementation of permission checker using current user context
/// </summary>
public class PermissionChecker : IPermissionChecker
{
    private readonly ICurrentUser _currentUser;
    private readonly HashSet<string> _permissions;
    private readonly Guid? _tenantId;

    public PermissionChecker(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
        _permissions = currentUser.Permissions?.ToHashSet() ?? [];
        _tenantId = currentUser.TenantId;
    }

    public bool HasPermission(string permission) => _permissions.Contains(permission);

    public bool HasAnyPermission(params string[] permissions) =>
        permissions.Any(p => _permissions.Contains(p));

    public bool HasAllPermissions(params string[] permissions) =>
        permissions.All(p => _permissions.Contains(p));

    public Guid? GetCurrentTenantId() => _tenantId;

    public bool CanAccessTenant(Guid tenantId)
    {
        // TODO: Implement tenant hierarchy check
        return _tenantId == tenantId || !_tenantId.HasValue;
    }
}
