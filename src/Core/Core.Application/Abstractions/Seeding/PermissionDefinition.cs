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
/// <param name="DefaultRoles">Role codes that receive this permission automatically when tenant roles are bootstrapped.</param>
/// <param name="RequiredAnyFeatures">
/// Optional list of alternative feature flags where any single enabled (<c>"true"</c>) feature
/// satisfies the permission gate (used when a permission spans platform admin and vendor portals).
/// When provided, <paramref name="RequiredFeature"/> should hold the primary canonical feature key.
/// </param>
/// <param name="IsGloballyAvailable">
/// Explicitly marks permissions that have no edition feature toggle because they are globally
/// available within their scope (e.g., global tenant self-service <c>profile.*</c>,
/// <c>tenants.view_self</c>, <c>identity_context.*</c>, or unflagged <c>PlatformOnly</c> operations).
/// Eliminates ambiguity from legacy <see langword="null"/> feature declarations.
/// </param>
/// <param name="RenamedFrom">Optional list of legacy permission codes migrated onto this definition.</param>
/// <param name="SupportedRecordScopes">
/// Optional list of canonical intra-tenant <c>RecordScope</c> values (<c>own</c>, <c>team</c>,
/// <c>tenant_all</c>, etc.) actively enforced on the server by the owning module for this action.
/// Null or empty indicates no per-action record scope customization applies (hidden in role UI).
/// </param>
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
    IReadOnlyList<string>? DefaultRoles = null,
    IReadOnlyList<string>? RequiredAnyFeatures = null,
    bool IsGloballyAvailable = false,
    IReadOnlyList<string>? RenamedFrom = null,
    IReadOnlyList<string>? SupportedRecordScopes = null
)
{
    /// <summary>Gets the canonical dot-separated permission code (<c>Resource.Action</c>).</summary>
    public string Code => $"{Resource}.{Action}";

    /// <summary>
    /// Returns the distinct ordered set of feature keys capable of satisfying this permission's
    /// feature requirement (combining <see cref="RequiredFeature"/> and <see cref="RequiredAnyFeatures"/>).
    /// </summary>
    public IReadOnlyList<string> GetEffectiveRequiredFeatures()
    {
        var keys = new List<string>();
        if (!string.IsNullOrWhiteSpace(RequiredFeature))
            keys.Add(RequiredFeature);

        if (RequiredAnyFeatures is not null)
        {
            foreach (var key in RequiredAnyFeatures)
            {
                if (
                    !string.IsNullOrWhiteSpace(key)
                    && !keys.Contains(key, StringComparer.OrdinalIgnoreCase)
                )
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    /// <summary>
    /// Gets whether this permission has explicit feature ownership — either one or more required
    /// feature keys or an explicit global-availability declaration.
    /// </summary>
    public bool HasExplicitFeatureOwnership =>
        IsGloballyAvailable || GetEffectiveRequiredFeatures().Count > 0;
}
