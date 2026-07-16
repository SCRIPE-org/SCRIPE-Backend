using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Staff business profile. Owned by HRMS, tenant-scoped. Links to an Identity
/// actor by stable ID only (no cross-module FK/navigation).
/// </summary>
public class StaffMember : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Optional stable link to an Identity Admin/User; null until access is needed.</summary>
    public string? IdentityUserId { get; set; }
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string? Email { get; set; }
    public string? JobTitle { get; set; }
    public new bool IsActive { get; set; }
}
