namespace Identity.Domain.Entities;

/// <summary>
/// Classifies a workspace as a platform user control plane or an enterprise module workspace.
/// </summary>
public enum WorkspaceType
{
    /// <summary>User workspaces: Identity, Tenants, Settings, Analytics, Compliance.</summary>
    User = 0,

    /// <summary>Module workspaces: CRM, HRMS, Finance, ERP — rendered as colored pills in the primary rail.</summary>
    Module = 1,
}
