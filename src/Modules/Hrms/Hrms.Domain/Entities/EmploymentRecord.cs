using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Employment record for a staff member. Tenant-scoped. References StaffMember by ID.
/// </summary>
public class EmploymentRecord : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string StaffMemberId { get; set; } = null!;
    public string EmploymentType { get; set; } = null!;
    public DateTime StartDate { get; set; }

    /// <summary>Null while employment is ongoing.</summary>
    public DateTime? EndDate { get; set; }
}
