using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// TenantPermission entity - tracks which permissions are available to a tenant.
/// When a tenant is created, the creator assigns a subset of their permissions.
/// </summary>
public class TenantPermission
{
    public Guid TenantId { get; set; }
    public Guid PermissionId { get; set; }

    /// <summary>
    /// The admin who assigned this permission to the tenant
    /// </summary>
    public Guid AssignedBy { get; set; }

    /// <summary>
    /// When this permission was assigned
    /// </summary>
    public DateTime AssignedAt { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Permission Permission { get; set; } = null!;
}
