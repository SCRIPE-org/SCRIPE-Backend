using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Effective-dated assignment of an employee or daily-wage worker to a contracting project/site.
/// </summary>
public class ProjectStaffAssignment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? ConstructionSiteId { get; set; }
    public Guid StaffMemberId { get; set; }
    public string? RoleOnProject { get; set; }
    public decimal AllocationPercentage { get; set; } = 100m;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsPrimary { get; set; }
    public new bool IsActive { get; set; } = true;

    public virtual HrmsProject Project { get; set; } = default!;
    public virtual ConstructionSite? ConstructionSite { get; set; }
    public virtual StaffMember StaffMember { get; set; } = default!;
}
