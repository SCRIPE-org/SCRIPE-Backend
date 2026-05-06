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

    // Navigation
    public virtual ICollection<MenuItem> MenuItems { get; set; } = [];
}
