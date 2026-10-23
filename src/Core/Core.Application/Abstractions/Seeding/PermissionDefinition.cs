namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Immutable definition of a single permission, provided by an IModulePermissionProvider.
/// Represents one unique Resource + Action pair with full metadata for display and filtering.
/// </summary>
/// <param name="Resource">Resource key (kebab-case plural noun, e.g. "admins", "crm-contacts").</param>
/// <param name="Action">Action key (e.g. "view", "create", "update", "delete").</param>
/// <param name="DescriptionEn">English description shown in the permissions UI.</param>
/// <param name="DescriptionAr">Arabic description shown in the permissions UI.</param>
/// <param name="NameEn">Short English display name.</param>
/// <param name="NameAr">Short Arabic display name.</param>
/// <param name="Category">Optional UI grouping category (e.g. "Admin Management").</param>
/// <param name="RequiredModule">Module name that must be active for this permission to be relevant.</param>
/// <param name="RequiredFeature">Feature flag key that must be enabled for this permission to be usable.</param>
/// <param name="PlatformOnly">
/// When true, never auto-granted to a tenant's own role regardless of RequiredFeature/module
/// matching — reachable only through an explicit platform-admin role assignment. Set this on
/// permissions that manage data across ALL tenants, not a tenant's own self-service data.
/// </param>
/// <summary>
/// Represents the PermissionDefinition type.
/// </summary>
public sealed record PermissionDefinition(
    string Resource,
    string Action,
    string DescriptionEn,
    string DescriptionAr,
    string NameEn,
    string NameAr,
    string? Category = null,
    string? RequiredModule = null,
    string? RequiredFeature = null,
    bool PlatformOnly = false,
    IReadOnlyList<string>? DefaultRoles = null
);
