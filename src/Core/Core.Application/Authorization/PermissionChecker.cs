using Core.Application.Abstractions;

namespace Core.Application.Authorization;

/// <summary>
/// Implementation of permission checker using current user context
/// </summary>
public class PermissionChecker : IPermissionChecker
{
    private readonly ICurrentUser _currentUser;
    private readonly HashSet<string> _permissions;
    private readonly Guid? _siteId;

    public PermissionChecker(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
        _permissions = currentUser.Permissions?.ToHashSet() ?? [];
        _siteId = currentUser.TenantId;
    }

    public bool HasPermission(string permission) => _permissions.Contains(permission);

    public bool HasAnyPermission(params string[] permissions) => 
        permissions.Any(p => _permissions.Contains(p));

    public bool HasAllPermissions(params string[] permissions) => 
        permissions.All(p => _permissions.Contains(p));

    public Guid? GetCurrentSiteId() => _siteId;

    public bool CanAccessSite(Guid siteId)
    {
        // TODO: Implement site hierarchy check
        return _siteId == siteId || !_siteId.HasValue;
    }
}
