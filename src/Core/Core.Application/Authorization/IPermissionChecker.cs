namespace Core.Application.Authorization;

/// <summary>
/// Service to check permissions programmatically (for use in handlers/services)
/// </summary>
public interface IPermissionChecker
{
    bool HasPermission(string permission);
    bool HasAnyPermission(params string[] permissions);
    bool HasAllPermissions(params string[] permissions);
    Guid? GetCurrentTenantId();
    bool CanAccessTenant(Guid tenantId);
}
