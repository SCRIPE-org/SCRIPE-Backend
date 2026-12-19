namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Immutable definition of a menu item, provided by an IModuleMenuProvider.
/// Used for smart-sync seeding: items are upserted by Slug (stable natural key).
///
/// Hierarchy is expressed via nested Children. The seeder flattens the tree,
/// resolving parent references by Slug before writing to the database.
/// </summary>
/// <param name="Slug">
/// Stable, globally unique natural key (kebab-case, e.g. "crm-contacts", "admin-roles").
/// This is the identity used for upsert — never change a Slug once deployed.
/// </param>
/// <param name="NameEn">English display name.</param>
/// <param name="NameAr">Arabic display name.</param>
/// <param name="Route">TanStack Router path (e.g. "/crm/contacts"). Null for group headers.</param>
/// <param name="Icon">Lucide icon name (e.g. "Users", "Shield", "BarChart3").</param>
/// <param name="SortOrder">Display order within parent or root level.</param>
/// <param name="Resource">Permission resource key that gates this menu item's visibility.</param>
/// <param name="FeatureFlag">Feature key that must be enabled for this item to appear.</param>
/// <param name="RequiresPlatformContext">True if item is only shown in platform admin context.</param>
/// <param name="RequiresTenantContext">True if item is only shown when a tenant is selected.</param>
/// <param name="Children">Nested child menu items (recursive).</param>
/// <summary>
/// Represents the MenuItemDefinition type.
/// </summary>
public sealed record MenuItemDefinition(
    string Slug,
    string NameEn,
    string NameAr,
    string? Route = null,
    string? Icon = null,
    int SortOrder = 0,
    string? Resource = null,
    string? FeatureFlag = null,
    bool RequiresPlatformContext = false,
    bool RequiresTenantContext = false,
    IReadOnlyList<MenuItemDefinition>? Children = null,
    IReadOnlyList<string>? RenamedFrom = null
);
