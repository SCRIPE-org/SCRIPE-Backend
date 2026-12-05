using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

public class StaffShiftAssignment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid StaffMemberId { get; set; }
    public Guid ShiftTemplateId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? CustomStartTime { get; set; }
    public TimeOnly? CustomEndTime { get; set; }

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual ShiftTemplate ShiftTemplate { get; set; } = default!;
}
