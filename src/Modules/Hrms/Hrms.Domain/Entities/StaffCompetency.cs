using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Competency held by a staff member. Tenant-scoped. References StaffMember by ID.
/// </summary>
public class StaffCompetency : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string StaffMemberId { get; set; } = null!;
    public string CompetencyName { get; set; } = null!;
    public string Level { get; set; } = null!;
}
