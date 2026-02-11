using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// TenantPermission entity — tracks which permissions are available to a tenant.
/// Extends AuditableEntity so the AuditableEntityInterceptor captures
/// who granted/revoked each tenant permission and when.
///
/// When a tenant is created, the creator assigns a subset of their permissions.
/// </summary>
public class TenantPermission : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }
    public Guid PermissionId { get; set; }

    /// <summary>
    /// The admin who originally assigned this permission to the tenant.
    /// Kept for backward compatibility; CreatedBy from AuditableEntity also tracks this.
    /// </summary>
    public Guid AssignedBy { get; set; }

    /// <summary>
    /// When this permission was originally assigned.
    /// Kept for backward compatibility; CreatedAt from AuditableEntity also tracks this.
    /// </summary>
    public DateTime AssignedAt { get; set; }

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Permission Permission { get; set; } = null!;
}
