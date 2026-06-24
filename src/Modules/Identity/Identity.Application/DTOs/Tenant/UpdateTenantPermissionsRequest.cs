namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to update a tenant's available permissions
/// </summary>
public sealed record UpdateTenantPermissionsRequest(
    List<string> PermissionIds
)
{ public byte[]? RowVersion { get; set; } }
