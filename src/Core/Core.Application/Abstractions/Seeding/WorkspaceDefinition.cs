namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Classifies a workspace as a platform admin control plane or an enterprise module workspace.
/// Defined in Core.Application so WorkspaceDefinition (the seeding contract) can reference it
/// without any dependency on Identity.Domain.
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
/// Platform context = no tenant drilled into (SuperAdmin sees system management pages).
/// Tenant context = admin has drilled into a specific tenant (or is a native tenant admin).
/// </summary>
public enum WorkspaceContextScope
{
    /// <summary>Visible in both platform and tenant contexts (e.g. Admin Console, Billing).</summary>
    Both = 0,

    /// <summary>Visible only at platform level when no tenant is selected (e.g. system-only admin pages).</summary>
    PlatformOnly = 1,

    /// <summary>Visible only when drilled into a tenant or as a native tenant admin (e.g. CRM, HRMS, ERP).</summary>
    TenantOnly = 2,
}

/// <summary>
/// Declares a workspace that a module wants to register or contribute to.
/// Workspaces are the top-level navigation contexts in the Nexus layout
/// (e.g. "Admin Console", "CRM", "HRMS", "ERP").
///
/// Multiple providers can share the same Key. The WorkspaceSeeder de-duplicates
/// by Key so registering "admin" from both Identity and Compliance is safe.
///
/// Color is expressed as OKLCH components for perceptually uniform theming.
/// The frontend maps (Hue, Chroma) → CSS custom properties per workspace.
/// </summary>
/// <param name="Key">Stable lowercase identifier (e.g. "admin", "crm", "hrms"). Never change once deployed.</param>
/// <param name="NameEn">English workspace title (e.g. "Admin Console").</param>
/// <param name="NameAr">Arabic workspace title (e.g. "لوحة التحكم").</param>
/// <param name="Icon">Lucide icon name for the primary rail button (e.g. "Shield", "Users").</param>
/// <param name="SortOrder">Display order in the primary rail (lower = higher).</param>
/// <param name="ColorHue">OKLCH hue angle 0-360. Admin=270(violet), CRM=280, HRMS=160(emerald), ERP=240(sapphire).</param>
/// <param name="ColorChroma">OKLCH chroma 0.0-0.4. Controls color saturation. Default ~0.18.</param>
/// <param name="Type">Workspace classification: Admin (system/tenant admin pages) or Module (CRM, HRMS, Finance, etc.).
/// Module workspaces render as colored pills in the primary rail and trigger layout mode switch on selection.
/// Defaults to Admin for backward compatibility.</param>
/// <summary>
/// Represents the WorkspaceDefinition type.
/// </summary>
public sealed record WorkspaceDefinition(
    string Key,
    string NameEn,
    string NameAr,
    string? Icon = null,
    int SortOrder = 0,
    int? ColorHue = null,
    double? ColorChroma = null,
    WorkspaceType Type = WorkspaceType.Admin,
    string? FeatureFlag = null,
    /// <summary>
    /// Controls workspace visibility based on the current navigation context.
    /// Both = visible everywhere. PlatformOnly = only when no tenant is selected.
    /// TenantOnly = only when drilled into a tenant or as a native tenant admin.
    /// Defaults to Both for backward compatibility.
    /// </summary>
    WorkspaceContextScope ContextScope = WorkspaceContextScope.Both,
    /// <summary>
    /// The default landing page route for this workspace when the admin has a TENANT selected
    /// (e.g. "/plugins/catalog" for the Plugins workspace when viewing a tenant).
    /// When set, the frontend uses this as the Home button destination and the navigation target on workspace switch.
    /// If null, the frontend falls back to the first leaf-page in the workspace menu tree.
    /// </summary>
    string? HomeRoute = null,
    /// <summary>
    /// The landing page route used when the admin is in PLATFORM context (no tenant selected).
    /// Examples: "/plugins/definitions" for Plugins (platform admin sees definitions, not catalog),
    ///           "/entitlements/billing-dashboard" for Billing (platform sees revenue, not invoices).
    /// If null, falls back to HomeRoute.
    /// </summary>
    string? PlatformHomeRoute = null,
    /// <summary>
    /// Optional explicit permission required to access this workspace (Gate 4).
    /// If set, admins MUST have this permission to see the workspace.
    /// If null, visibility is auto-computed: workspace visible if admin has ≥ 1 permission
    /// for any menu item inside it (Gate 5 — zero-config).
    /// Format: "workspaces.{key}.access" (e.g., "workspaces.crm.access").
    /// </summary>
    string? RequiredPermission = null,
    /// <summary>
    /// Optional legacy workspace keys migrated to this workspace key on catalog sync.
    /// </summary>
    IReadOnlyList<string>? RenamedFrom = null
);
