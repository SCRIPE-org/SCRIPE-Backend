using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

public class StaffScheduleAssignment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid StaffMemberId { get; set; }
    public Guid WorkScheduleId { get; set; }
    public DateOnly EffectiveStartDate { get; set; }
    public DateOnly? EffectiveEndDate { get; set; }
    public bool IsPrimary { get; set; } = true;

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual WorkSchedule WorkSchedule { get; set; } = default!;
}
