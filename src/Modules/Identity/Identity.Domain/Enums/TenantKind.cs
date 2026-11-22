namespace Identity.Domain.Enums;

/// <summary>
/// Distinguishes external commercial customer tenants from internal company workspaces.
/// </summary>
public enum TenantKind
{
    /// <summary>External commercial customer organization.</summary>
    Customer = 0,

    /// <summary>Internal company sovereign workspace (e.g., SCRIPE).</summary>
    Internal = 1,
}
