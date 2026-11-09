using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Classifies a workspace as a platform admin control plane or an enterprise module workspace.
/// </summary>
public enum WorkspaceType
{
    /// <summary>Admin workspaces: Identity, Tenants, Settings, Analytics, Compliance.</summary>
    Admin = 0,

    /// <summary>Module workspaces: CRM, HRMS, Finance, ERP — rendered as colored pills in the primary rail.</summary>
    Module = 1,
}

/// <summary>
/// Controls workspace visibility based on the current navigation context.
/// Mirrors Core.Application.Abstractions.Seeding.WorkspaceContextScope
/// (separate enum to avoid cross-layer dependency).
/// </summary>
public enum WorkspaceContextScope
{
    /// <summary>Visible in both platform and tenant contexts.</summary>
    Both = 0,

    /// <summary>Visible only at platform level (no tenant drilled into).</summary>
    PlatformOnly = 1,

    /// <summary>Visible only when drilled into a tenant or as a native tenant admin.</summary>
    TenantOnly = 2,
}

/// <summary>
/// A workspace is a top-level navigation context in the Nexus dual-rail layout.
/// Examples: "Admin Console", "CRM", "HRMS", "ERP".
///
/// Workspaces are seeded from IModuleMenuProvider.Workspace declarations at startup
/// (smart-sync by Key). SuperAdmins can rename, reorder, disable, and create
/// custom workspaces from the Menu Management page.
///
/// IsSystem = true → seeded by a provider. Can be renamed/reordered but NOT deleted.
/// IsSystem = false → created by SuperAdmin. Fully deletable.
/// </summary>
public class Workspace : AuditableEntity<Guid>
{
    /// <summary>
    /// Stable lowercase identifier used as the natural sync key.
    /// Examples: "admin", "crm", "hrms", "erp".
    /// NEVER change this value once deployed — it is the foreign key in MenuItems.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Key { get; set; } = null!;

    /// <summary>
    /// English workspace title displayed in the primary rail tooltip and secondary rail header.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string NameEn { get; set; } = null!;

    /// <summary>
    /// Arabic workspace title.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string NameAr { get; set; } = null!;

    /// <summary>
    /// Lucide icon name for the primary rail icon button (e.g. "Shield", "Users", "BarChart3").
    /// </summary>
    [MaxLength(100)]
    public string? Icon { get; set; }

    /// <summary>
    /// Display order in the primary rail (ascending). Workspaces with lower SortOrder appear first.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// True if this workspace was seeded by a module provider (IModuleMenuProvider).
    /// System workspaces cannot be deleted but can be renamed, reordered, or disabled.
    /// </summary>
    public bool IsSystem { get; set; } = true;

    /// <summary>
    /// When false, this workspace is hidden from all users regardless of permissions.
    /// Allows platform admins to temporarily hide a workspace without deleting it.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// OKLCH hue angle (0–360) for workspace-specific context theming.
    /// Examples: 270 = violet (Admin), 280 = deep violet (CRM), 160 = emerald (HRMS), 240 = sapphire (ERP).
    /// Null → uses the application default accent color.
    /// </summary>
    public int? ColorHue { get; set; }

    /// <summary>
    /// OKLCH chroma (0.0–0.4) controlling color saturation.
    /// Higher values = more vivid. Default is ~0.18.
    /// Null → uses the application default.
    /// </summary>
    public double? ColorChroma { get; set; }

    /// <summary>
    /// Workspace classification. Admin = system/tenant admin pages (Dashboard, Users, Roles, Settings).
    /// Module = enterprise workspace (CRM, HRMS, Finance) rendered as a colored pill in the primary rail.
    /// Defaults to Admin for backward compatibility with migrated data.
    /// </summary>
    public WorkspaceType Type { get; set; } = WorkspaceType.Admin;

    /// <summary>
    /// Controls workspace visibility based on the current navigation context.
    /// Both = visible everywhere (default). PlatformOnly = only when no tenant is selected.
    /// TenantOnly = only when drilled into a tenant or as a native tenant admin.
    /// </summary>
    public WorkspaceContextScope ContextScope { get; set; } = WorkspaceContextScope.Both;

    /// <summary>
    /// Optional. If set (e.g. "crm", "hrms"), the workspace and its menus will only be visible
    /// if the current tenant's subscription includes this module in its LicensedModules list.
    /// This resolves Gap B (dynamic module filtering per tenant).
    /// </summary>
    [MaxLength(100)]
    public string? FeatureFlag { get; set; }

    /// <summary>
    /// The default landing page route for this workspace.
    /// Examples: "/" for the admin workspace, "/crm" for CRM, "/entitlements/billing-dashboard" for Billing.
    /// When set, the frontend uses this for the Home button and workspace switch navigation.
    /// If null, the frontend falls back to the first leaf-page in the workspace menu tree.
    /// </summary>
    [MaxLength(500)]
    public string? HomeRoute { get; set; }

    /// <summary>
    /// The default landing page route used when the admin is in PLATFORM context (no tenant selected).
    /// If null, the frontend falls back to HomeRoute.
    /// Examples: "/plugins/definitions" (platform admin sees definitions, not the tenant catalog).
    /// </summary>
    [MaxLength(500)]
    public string? PlatformHomeRoute { get; set; }

    /// <summary>
    /// Optional explicit permission required to access this workspace (Gate 4).
    /// If set, the admin MUST have this permission in their role to see the workspace,
    /// regardless of menu item permissions.
    /// If null, visibility is auto-computed from menu item permissions (Gate 5):
    /// the workspace is visible if the admin has ≥ 1 permission for any menu item inside it.
    /// Format: "workspaces.{key}.access" (e.g., "workspaces.crm.access").
    /// </summary>
    [MaxLength(200)]
    public string? RequiredPermission { get; set; }

    // Navigation
    public virtual ICollection<MenuItem> MenuItems { get; set; } = [];
}
