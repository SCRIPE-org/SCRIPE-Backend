using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Coach assignment to an operational TrainingGroup.
/// Staff member identity is validated via IStaffReader and sport suitability via ISportsCoreContract.
/// </summary>
public sealed class TrainingGroupCoach : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid GroupId { get; set; }
    public TrainingGroup? Group { get; set; }

    /// <summary>
    /// Staff member identifier in HRMS.
    /// </summary>
    public Guid StaffMemberId { get; set; }

    public GroupCoachRole Role { get; set; } = GroupCoachRole.HeadCoach;

    public DateOnly AssignedDate { get; set; }
    public DateOnly? UnassignedDate { get; set; }
}
