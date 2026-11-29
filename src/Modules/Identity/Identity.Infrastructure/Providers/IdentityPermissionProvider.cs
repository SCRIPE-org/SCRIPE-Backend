using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines permission declarations for the Identity, Tenancy, Security, and Customization modules.
/// </summary>
public sealed partial class IdentityPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Gets the owning module name for this permission provider.
    /// </summary>
    public string ModuleName => "Identity";

    /// <summary>
    /// Returns all Identity module permission definitions.
    /// </summary>
    /// <returns>A read-only list of permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        [
            .. GetAdminAndRolePermissions(),
            .. GetGroupAndTenantPermissions(),
            .. GetMenuAuditAnalyticsPermissions(),
            .. GetSystemAndAuthPermissions(),
            .. GetUserAndContextPermissions(),
        ];
}
