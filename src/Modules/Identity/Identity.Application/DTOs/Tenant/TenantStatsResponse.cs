namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO containing statistics for a tenant.
/// Used in the tenant detail page dashboard cards.
/// </summary>
public sealed record TenantStatsResponse
{
    /// <summary>Number of admins assigned to this tenant</summary>
    public int AdminsCount { get; init; }
    
    /// <summary>Number of roles defined for this tenant</summary>
    public int RolesCount { get; init; }
    
    /// <summary>Number of direct child tenants (sub-tenants)</summary>
    public int SubTenantsCount { get; init; }
    
    /// <summary>Number of permissions available to this tenant</summary>
    public int PermissionsCount { get; init; }
}
