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
