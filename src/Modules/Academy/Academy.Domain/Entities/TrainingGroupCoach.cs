using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Coach assignment to an operational TrainingGroup.
/// Coach personnel identity is validated via IPersonnelDirectoryReader and sport suitability via ISportsCoreContract.
/// </summary>
public sealed class TrainingGroupCoach : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid GroupId { get; set; }
    public TrainingGroup? Group { get; set; }

    /// <summary>
    /// Coach personnel identifier (HRMS staff member or PartyKernel person).
    /// </summary>
    public Guid StaffMemberId { get; set; }

    public GroupCoachRole Role { get; set; } = GroupCoachRole.HeadCoach;

    public DateOnly AssignedDate { get; set; }
    public DateOnly? UnassignedDate { get; set; }
}
