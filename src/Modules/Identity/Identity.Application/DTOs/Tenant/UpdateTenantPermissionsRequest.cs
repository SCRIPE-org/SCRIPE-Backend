namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to update a tenant's available permissions
/// </summary>
public sealed record UpdateTenantPermissionsRequest(List<string> PermissionIds)
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}
