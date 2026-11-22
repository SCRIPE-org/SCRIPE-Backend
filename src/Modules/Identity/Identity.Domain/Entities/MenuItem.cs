using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// MenuItem entity for dynamic navigation menus.
/// Supports hierarchical structure, permission-based filtering,
/// bilingual names, and role-level visibility control.
///
/// WorkspaceId links this item to a Workspace for the Nexus dual-rail layout.
/// IsSystem = true → managed by an IModuleMenuProvider (smart-sync protected).
/// IsSystem = false → created by a SuperAdmin (fully user-editable).
/// </summary>
public class MenuItem : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>Stable programmatic slug identifying this menu item.</summary>
    [Required]
    [MaxLength(100)]
    public string Slug { get; set; } = null!;

    /// <summary>
    /// English display name.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string NameEn { get; set; } = null!;

    /// <summary>
    /// Arabic display name.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string NameAr { get; set; } = null!;

    /// <summary>Navigation route path rendered when clicking the menu item.</summary>
    [MaxLength(500)]
    public string? Href { get; set; }

    /// <summary>Lucide icon name associated with this menu item.</summary>
    [MaxLength(100)]
    public string? Icon { get; set; }

    /// <summary>Display sort order relative to sibling menu items.</summary>
    public int Order { get; set; }

    /// <summary>Optional parent menu item ID for nested navigation groups.</summary>
    public Guid? ParentMenuItemId { get; set; }

    /// <summary>
    /// Resource name for permission lookup (e.g., "admins", "roles").
    /// Used to resolve actions: {resource}.view, {resource}.create, etc.
    /// </summary>
    [MaxLength(100)]
    public string? Resource { get; set; }

    /// <summary>
    /// JSON array of tenant IDs or scope rules.
    /// null = visible to all tenants.
    /// ["id1", "id2"] = only these tenants.
    /// </summary>
    [MaxLength(2000)]
    public string? TenantScopeJson { get; set; }

    /// <summary>
    /// When true, this menu item is only visible to system admins without a tenant context.
    /// Tenant admins, or system admins drilling down into a tenant, will NOT see this item.
    /// </summary>
    public bool RequiresPlatformContext { get; set; }

    /// <summary>
    /// When true, this menu item is only visible to admins who have a tenant context
    /// (either their own TenantId, or via drill-down ContextTenantId).
    /// System super admins with no tenant context will NOT see this item
    /// unless they drill-down into a specific tenant.
    /// </summary>
    public bool RequiresTenantContext { get; set; }

    /// <summary>
    /// Optional feature flag dependency.
    /// </summary>
    [MaxLength(100)]
    public string? FeatureFlag { get; set; }

    /// <summary>
    /// The workspace this menu item belongs to (for Nexus dual-rail layout).
    /// Null = visible in all workspaces (legacy / fallback behaviour).
    /// </summary>
    public Guid? WorkspaceId { get; set; }

    /// <summary>
    /// True when this item was seeded by an IModuleMenuProvider.
    /// Provider-seeded items are upserted on startup; display names and routes
    /// are refreshed, but admin-only fields (Order, TenantScopeJson) are preserved.
    /// False items are created by SuperAdmins and are never auto-modified by seeders.
    /// </summary>
    public bool IsSystem { get; set; } = true;

    // Navigation
    /// <summary>Parent menu item in the hierarchy, if nested.</summary>
    public virtual MenuItem? ParentMenuItem { get; set; }

    /// <summary>Child menu items grouped under this menu item.</summary>
    public virtual ICollection<MenuItem> Children { get; set; } = [];

    /// <summary>Role visibility mappings attached to this menu item.</summary>
    public virtual ICollection<RoleMenuItem> RoleMenuItems { get; set; } = [];

    /// <summary>Owning workspace containing this menu item.</summary>
    public virtual Workspace? Workspace { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Creates a shallow copy of this MenuItem for safe mutation in read-only query handlers.
    /// Navigation properties are intentionally excluded (not needed for menu building).
    /// </summary>
    public MenuItem ShallowClone() =>
        new()
        {
            Id = Id,
            Slug = Slug,
            NameEn = NameEn,
            NameAr = NameAr,
            Href = Href,
            Icon = Icon,
            Order = Order,
            ParentMenuItemId = ParentMenuItemId,
            Resource = Resource,
            TenantScopeJson = TenantScopeJson,
            RequiresPlatformContext = RequiresPlatformContext,
            RequiresTenantContext = RequiresTenantContext,
            FeatureFlag = FeatureFlag,
            WorkspaceId = WorkspaceId,
            IsSystem = IsSystem,
            IsDeleted = IsDeleted,
            IsActive = IsActive,
        };
}
