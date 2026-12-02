using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Effective-dated assignment of a staff member to an organization unit.
/// Tenant-scoped. References StaffMember and the Organization unit by ID only.
/// </summary>
public class StaffAssignment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string StaffMemberId { get; set; } = null!;
    public string OrganizationUnitId { get; set; } = null!;
    public string AssignmentType { get; set; } = null!;
    public DateTime ValidFrom { get; set; }

    /// <summary>Null while the assignment is open-ended.</summary>
    public DateTime? ValidTo { get; set; }
}
